using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes;

/// <summary>
/// Phase 3, step 9 (06_renewals): contracts Master Accounting renewed IN PLACE by hand, renewed in the book with the
/// plug-in's own Renew logic (ScpContractRenewal -- the same class the contract screen's "Renew..." uses), so the old
/// terms are kept in zSCP2_ContractRenewal and the contract's audit, and the meter keeps its ItemMeterKey.
///
/// ONLY after the plug-in build with Renew is installed in the book (its migrations add dbo.zSCP2_ContractRenewal),
/// and after steps 7 and 8. RE-RUN IT AFTER EVERY PHASE-3 RELOAD: 03b re-creates the migrated contracts and meters,
/// which puts the old terms back. NOT YET RUN ON AED_ATPNEW (27/11: run on the copy AED_ATPNEW_REPLAYRN only).
///
/// The list below is PROVISIONAL until Jean confirms the terms:
///   CSSI 00003208 (BEEANTAH, 3000-B0025, S/N 2KF01014, RAKHL/034). Every master (Master Accounting setup, the
///   client Excel CUSTOMER DETAIL row 1974, Jean's sheet) says RA-36 x 130, 1/10/2023 - 30/9/2026, PREPAYMENT; the
///   machine replaced CSSI 00001292 on 19/6/2026 and kept counting (Jul 35/36, Aug 36/36, Sep "MONTHLY RENTAL" 130).
///   Master Accounting's October invoice MR2610.1033 (28/10/2026) bills "MONTHLY RENTAL (1/60)" 150.00 RA-60MTH SV-6,
///   typed over the machine's RA-36 130 meter line by hand. Renewed here: RA_36 -> RA_60, 150, 60 months, start
///   1/11/2026 (the contract bills in advance, so the October invoice pays November = month 1 of 60), expiry
///   31/10/2031.
///
/// Usage:  renewals.exe BOOK              check + preview only, nothing is written
///         renewals.exe BOOK --apply      renew (one transaction per contract); running it twice changes nothing
/// Refuses unless DB_NAME() = BOOK, BOOK is AED_ATPNEW or a copy of it (AED_ATPNEW_*), and the table exists.
/// Build:  csc /nologo /target:exe /platform:x64 /out:renewals.exe /r:"<plug-in dir>\ServiceContractPhotocopier.dll"
///             /r:"<AC>\AutoCount.dll" /r:"<AC>\AutoCount.Accounting.dll" /r:System.Data.dll Renewals.cs
///         The plug-in folder is RENEW_PLUGIN_DIR (default ServiceContractPhotocopier\bin\RN).
/// </summary>
internal static class Renewals
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("RENEW_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\RN";

    private sealed class Term
    {
        public string ContractNo, Machine, FromType, ToType, Remark;
        public decimal FromPrice, ToPrice;
        public int FromMonths, ToMonths;
        public DateTime Start, Expiry;
        public int PreviewYear, PreviewMonth;
    }

    private static readonly Term[] LIST = new Term[]
    {
        new Term
        {
            ContractNo = "CSSI 00003208", Machine = "CSSI 00003208",
            FromType = "RA_36", FromPrice = 130m, FromMonths = 36,
            ToType = "RA_60", ToPrice = 150m, ToMonths = 60,
            Start = new DateTime(2026, 11, 1), Expiry = new DateTime(2031, 10, 31),
            PreviewYear = 2026, PreviewMonth = 10,
            Remark = "PROVISIONAL until Jean confirms: Master Accounting MR2610.1033 (28/10/2026) billed RA-60MTH " +
                     "\"MONTHLY RENTAL (1/60)\" 150.00 SV-6 by hand; every master still says RA-36 x 130 " +
                     "(1/10/2023-30/9/2026, prepayment). Phase 3 step 06 (renewals.exe)."
        },
    };

    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs a)
        {
            string n = new AssemblyName(a.Name).Name;
            string p = Path.Combine(PLUGIN_DIR, n + ".dll");
            if (File.Exists(p)) return Assembly.LoadFrom(p);
            p = Path.Combine(AC, n + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        if (args.Length < 1) { Console.WriteLine("usage: renewals.exe BOOK [--apply]"); return 1; }
        try { return Run(args[0], args.Length > 1 && args[1] == "--apply"); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string book, bool apply)
    {
        if (!book.Equals("AED_ATPNEW", StringComparison.OrdinalIgnoreCase)
            && !book.StartsWith("AED_ATPNEW_", StringComparison.OrdinalIgnoreCase))
            throw new Exception("BOOK must be AED_ATPNEW or a copy of it (AED_ATPNEW_...)");
        DBSetting db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", book, false);
        string actual = Convert.ToString(db.ExecuteScalar("SELECT DB_NAME()"));
        if (!actual.Equals(book, StringComparison.OrdinalIgnoreCase)) throw new Exception("Wrong book: connected to " + actual);
        if (!ScpContractRenewal.TableExists(db))
            throw new Exception("No dbo." + ScpContractRenewal.TABLE + ": install the plug-in build with Renew (its migrations) first");
        Console.WriteLine("book " + actual + ", plug-in " + typeof(ScpContractRenewal).Assembly.Location + (apply ? ", APPLY" : ", check only"));

        int done = 0, kept = 0, stop = 0;
        foreach (Term t in LIST)
        {
            Console.WriteLine();
            Console.WriteLine("=== " + t.ContractNo + " / " + t.Machine + ": " + t.FromType + " x " + t.FromPrice + " (" + t.FromMonths + ") -> " +
                              t.ToType + " x " + t.ToPrice + " (" + t.ToMonths + ") from " + t.Start.ToString("dd/MM/yyyy") +
                              ", expiry " + t.Expiry.ToString("dd/MM/yyyy"));
            object ko = db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = ?", t.ContractNo);
            if (ko == null || ko == DBNull.Value) { Console.WriteLine("  STOP: contract not in the book"); stop++; continue; }
            long ck = Convert.ToInt64(ko);
            RenewalRequest q = ScpContractRenewal.Load(db, ck, DateTime.Today);
            RenewalLine line = null;
            foreach (RenewalLine x in q.Lines)
            {
                x.Tick = false;
                if (x.HasRental && x.ServiceItemNo == t.Machine && (x.OldMeterType == t.FromType || x.OldMeterType == t.ToType)) line = x;
            }
            if (line == null) { Console.WriteLine("  STOP: machine " + t.Machine + " has no " + t.FromType + " / " + t.ToType + " rental meter -- check by hand"); stop++; continue; }
            bool already = line.OldMeterType == t.ToType && line.OldPrice == t.ToPrice && line.OldMonths == t.ToMonths
                           && line.OldStart.HasValue && line.OldStart.Value == t.Start && q.OldExpiry.HasValue && q.OldExpiry.Value == t.Expiry;
            if (already) { Console.WriteLine("  already renewed to these terms -- nothing to do"); kept++; continue; }
            if (line.OldMeterType != t.FromType || line.OldPrice != t.FromPrice || line.OldMonths != t.FromMonths)
            {
                Console.WriteLine("  STOP: the meter is " + line.OldMeterType + " x " + line.OldPrice + " (" + line.OldMonths + "), not the expected old terms -- check by hand");
                stop++; continue;
            }
            line.Tick = true;
            line.NewMeterType = t.ToType;
            line.NewPrice = t.ToPrice;
            line.NewMonths = t.ToMonths;
            line.NewStart = t.Start;
            // the machine's own expiry follows when it has one (Apply); the contract's:
            q.NewExpiry = t.Expiry;
            q.NewRefNo = "";
            q.Remark = t.Remark;
            q.PreviewYear = t.PreviewYear;
            q.PreviewMonth = t.PreviewMonth;
            RenewalCheck c = ScpContractRenewal.Check(db, q);
            Console.WriteLine(Indent(c.Report()));
            if (!c.Ok) { stop++; continue; }
            if (!apply) continue;
            RenewalResult r = ScpContractRenewal.Apply(db, q, "MIGRATION");
            Console.WriteLine("  " + r.Message + (r.Done ? "  (renewal " + r.RenewalId + ")" : ""));
            if (!r.Done) { stop++; continue; }
            done++;
            // what the book now says, and what the October invoice prints with the SAVED terms
            RenewalRequest after = ScpContractRenewal.Load(db, ck, DateTime.Today);
            foreach (RenewalLine x in after.Lines)
                if (x.ItemMeterKey == line.ItemMeterKey)
                    Console.WriteLine("  meter " + x.ItemMeterKey + " now " + x.OldMeterType + " x " + x.OldPrice + " (" + x.OldMonths + ") from " +
                                      (x.OldStart.HasValue ? x.OldStart.Value.ToString("dd/MM/yyyy") : "-") + "; contract expiry " +
                                      (after.OldExpiry.HasValue ? after.OldExpiry.Value.ToString("dd/MM/yyyy") : "-") + ", inactive " + after.Inactive);
            RenewalState st = ScpContractRenewal.State(db, ck, DateTime.Today);
            Console.WriteLine("  renewable now: " + st.CanRenew + (st.Why.Length > 0 ? " (" + st.Why + ")" : "") + ", history rows: " +
                              ScpContractRenewal.History(db, ck).Rows.Count);
        }
        Console.WriteLine();
        Console.WriteLine((apply ? "renewed " + done + ", " : "") + "already done " + kept + ", stopped " + stop);
        return stop > 0 ? 3 : 0;
    }

    private static string Indent(string s)
    {
        return "  " + (s ?? "").Replace("\r\n", "\r\n  ");
    }
}
