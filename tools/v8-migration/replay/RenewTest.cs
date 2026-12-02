using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes;

/// <summary>
/// Renew (same-contract renewal, 27/11) tested on the copy AED_ATPNEW_REPLAYRN ONLY (refuses any other book).
/// renewtest.exe rules   -- before 00003208 is renewed: the "Renew..." button rules (ScpContractRenewal.State) on
///                          contracts of every kind, the RENEW CONTRACT right, the overlap refusal with test stamps
///                          (accrual / in advance), a stamp arriving after the dialog was opened (Apply refuses), and
///                          an auto-retired contract renewed and re-activated. Everything it changes is put back.
/// renewtest.exe doc     -- after 00003208 is renewed (phase3\renewals.exe --apply): its REAL October invoice
///                          (MeterInvoiceGenerator, as Generate does), the lines checked against MR2610.1033, a second
///                          renewal checked against the real stamps (refused inside the month the invoice prepaid),
///                          the invoice deleted (ScpInvoiceDelete) and the stamps released, then the staged rows the
///                          test left removed so the copy is as it was for the replay.
/// Saving invoices needs the eval-licence counter loop beside it (DB_NAME() guard on the copy).
/// </summary>
internal static class RenewTest
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("REPLAY_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\RN";
    private const string BOOK = "AED_ATPNEW_REPLAYRN";
    private const string MIG = "Data Source=localhost,1433;Initial Catalog=ATP_MIG;User ID=sa;Password=rs6663;";
    private const int Y = 2026, M = 10;
    private static DBSetting _db;
    private static int _fail;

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
        try { return Run(args.Length > 0 ? args[0] : "rules"); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string what)
    {
        _db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", BOOK, false);
        string actual = Convert.ToString(_db.ExecuteScalar("SELECT DB_NAME()"));
        if (!actual.Equals(BOOK, StringComparison.OrdinalIgnoreCase)) throw new Exception("connected to " + actual);
        new AutoCount.Authentication.UserSession(_db);
        if (!AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN")) throw new Exception("login failed");
        W("book " + actual + ", plug-in " + typeof(ScpContractRenewal).Assembly.Location + ", today " + DateTime.Today.ToString("dd/MM/yyyy"));
        if (what == "rules") { Rules(); Right(); Overlap(); Reactivate(); Warnings(); }
        else if (what == "warnings") Warnings();
        else if (what == "doc") Doc();
        else if (what == "state") Rules();
        else if (what == "right") Right();
        W(_fail == 0 ? "ALL CHECKS PASSED" : _fail + " CHECK(S) FAILED");
        return _fail == 0 ? 0 : 1;
    }

    private static void W(string s) { Console.WriteLine(s); }

    private static void Expect(bool ok, string what)
    {
        W("  [" + (ok ? "ok" : "FAIL") + "] " + what);
        if (!ok) _fail++;
    }

    private static void Exec(string sql)
    {
        _db.ExecuteNonQuery("IF DB_NAME() <> N'" + BOOK + "' THROW 50000, 'wrong book', 1; " + sql);
    }

    private static DataTable Q(string sql) { return _db.GetDataTable(sql, false); }

    private static long Ck(string no)
    {
        return Convert.ToInt64(_db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = ?", no));
    }

    // ───────────────────────────── the button ─────────────────────────────

    private static void Rules()
    {
        W("=== A. the Renew button: ScpContractRenewal.State (today " + DateTime.Today.ToString("dd/MM/yyyy") + ")");
        string[][] cases = new string[][]
        {
            new string[] { "CSSI 00003208", "?", "in advance, RA_36 from 1/10/2023: rental month 39 of 36 in Nov 2026 (provisional expiry 31/01/2027)" },
            new string[] { "CSSI 00000029", "N", "in advance, RA_60 from 1/12/2023: month 36 of 60, expiry 2028" },
            new string[] { "CSSI 3743",     "Y", "with copies, RA_36 from 1/12/2023: month 36 of 36 = its last month" },
            new string[] { "CSSI 3907",     "Y", "in advance, RA_12 from 1/1/2026: the Nov bill pays month 12 of 12" },
            new string[] { "CSSI 3850",     "Y", "expired 14/11/2026 (not auto-retired yet: its final month)" },
            new string[] { "CSSI 3932",     "N", "no rental meter, expiry 30/11/2027" },
            new string[] { "CSSI 3761",     "N", "in advance, RA_60 from 1/10/2026: month 3 of 60" },
        };
        foreach (string[] c in cases)
        {
            RenewalState st = ScpContractRenewal.State(_db, Ck(c[0]), DateTime.Today);
            string want = c[1];
            if (want == "?") want = st.HasHistory ? "N" : "Y";   // 00003208: renewable until it is renewed
            Expect((st.CanRenew ? "Y" : "N") == want, c[0] + " (" + c[2] + "): Renew " + (st.CanRenew ? "SHOWN" : "hidden") +
                   (st.Why.Length > 0 ? " -- " + st.Why : "") + (st.HasHistory ? "; history: yes" : ""));
        }
    }

    private static void Right()
    {
        W("=== B. the RENEW CONTRACT right (the button also needs it)");
        // the rights PluginMain.BeforeLoad registers when AutoCount loads the plug-in
        typeof(PluginMain).GetMethod("RegisterAccessRights", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        bool had = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.AccessRight WHERE CmdID = 'CMD_SCP_RENEW_CONTRACT' AND UserID = 'ADMIN'")) > 0;
        Exec("DELETE FROM dbo.AccessRight WHERE CmdID = 'CMD_SCP_RENEW_CONTRACT' AND UserID = 'ADMIN'");
        Relogin();
        bool before = ScpContractRenewal.CanRenewRight();
        Exec("INSERT INTO dbo.AccessRight (CmdID, UserID) VALUES ('CMD_SCP_RENEW_CONTRACT', 'ADMIN')");
        Relogin();
        bool after = ScpContractRenewal.CanRenewRight();
        AutoCount.Authentication.UserSession us = AutoCount.Authentication.UserSession.CurrentUserSession;
        W("  session user " + (us == null ? "-" : us.LoginUserID) + ", rights object " + (us == null || us.AccessRight == null ? "-" : us.AccessRight.GetType().Name) +
          ", CMD_SHOW_SCP_CONTRACT " + (us != null && us.AccessRight != null && us.AccessRight.IsAccessible("CMD_SHOW_SCP_CONTRACT")) +
          ", CMD_SCP_RENEW_CONTRACT " + (us != null && us.AccessRight != null && us.AccessRight.IsAccessible("CMD_SCP_RENEW_CONTRACT")));
        Expect(!before && after, "ADMIN without the AccessRight row: " + before + " (button hidden); with it: " + after + " (button shown)" +
               (had ? "" : " -- the grant is left on the copy so the screens can be tried there"));
    }

    private static void Relogin()
    {
        new AutoCount.Authentication.UserSession(_db);
        if (!AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN")) throw new Exception("login failed");
        // the session keeps the user's rights in a cache (AccessRightSQL.RefreshCache), as AutoCount does until the next log-in
        AutoCount.Authentication.UserSession.CurrentUserSession.AccessRight.RefreshCache();
    }

    // ───────────────────────────── overlap ─────────────────────────────

    private static long FirstRentalMeter(long ck)
    {
        RenewalRequest q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        foreach (RenewalLine x in q.Lines) if (x.HasRental) return x.ItemMeterKey;
        throw new Exception("no rental meter");
    }

    private static RenewalCheck TryStart(long ck, long meter, DateTime start, out RenewalRequest q)
    {
        q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        foreach (RenewalLine x in q.Lines)
        {
            x.Tick = x.ItemMeterKey == meter;
            if (x.Tick) { x.NewStart = start; x.NewMonths = 36; x.NewPrice = x.OldPrice > 0m ? x.OldPrice : 100m; x.NewMeterType = x.OldMeterType; }
        }
        q.NewExpiry = ScpContractRenewal.DefaultExpiry(q);
        q.PreviewYear = 2026; q.PreviewMonth = 11;
        return ScpContractRenewal.Check(_db, q, false);
    }

    private static string Errors(RenewalCheck c) { return c.Errors.Count == 0 ? "(no error)" : string.Join(" | ", c.Errors.ToArray()); }

    private static void Overlap()
    {
        W("=== C. overlap with months already billed (test stamps on the copy, removed after)");
        // accrual: a stamp for Oct 2026 paid Oct 2026
        long ca = Ck("CSSI 3743"); long ma = FirstRentalMeter(ca);
        long cp = Ck("CSSI 3907"); long mp = FirstRentalMeter(cp);
        try
        {
            Exec("INSERT INTO dbo.zSCP2_MeterEntry (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, InvoicedDocNo, InvoicedAt) " +
                 "VALUES (" + ma + ", 2026, 10, 0, '2026-10-28', 'MANUAL', 'Y', N'RENEWTEST-A', GETDATE()), " +
                 "(" + mp + ", 2026, 10, 0, '2026-10-28', 'MANUAL', 'Y', N'RENEWTEST-P', GETDATE())");
            RenewalRequest q;
            RenewalCheck c = TryStart(ca, ma, new DateTime(2026, 10, 1), out q);
            Expect(!c.Ok && Errors(c).Contains("already billed"), "with copies, Oct 2026 stamped, new start 1/10/2026 -> REFUSED: " + Errors(c));
            c = TryStart(ca, ma, new DateTime(2026, 11, 1), out q);
            Expect(c.Ok, "with copies, new start 1/11/2026 -> allowed " + Errors(c));
            c = TryStart(ca, ma, new DateTime(2027, 1, 1), out q);
            bool gap = false; foreach (string w in c.Warnings) if (w.Contains("NEW price")) gap = true;
            Expect(c.Ok && gap, "with copies, new start 1/1/2027 -> allowed with the gap warning (Nov-Dec bill the new price, (1/N))");
            // in advance: the Oct 2026 invoice already paid NOVEMBER
            c = TryStart(cp, mp, new DateTime(2026, 11, 1), out q);
            Expect(!c.Ok && Errors(c).Contains("NOV 2026"), "in advance, Oct 2026 stamped (it paid Nov), new start 1/11/2026 -> REFUSED: " + Errors(c));
            c = TryStart(cp, mp, new DateTime(2026, 12, 1), out q);
            Expect(c.Ok, "in advance, new start 1/12/2026 -> allowed " + Errors(c));

            W("=== D. a stamp that arrives after the dialog was opened: Apply refuses, nothing changes");
            Exec("DELETE FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocNo = N'RENEWTEST-P'");
            c = TryStart(cp, mp, new DateTime(2026, 11, 1), out q);
            Expect(c.Ok, "in advance, no stamp: new start 1/11/2026 passes the check");
            string before = MeterRow(mp);
            Exec("INSERT INTO dbo.zSCP2_MeterEntry (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, ReadingDate, Source, Invoiced, InvoicedDocNo, InvoicedAt) " +
                 "VALUES (" + mp + ", 2026, 10, 0, '2026-10-28', 'MANUAL', 'Y', N'RENEWTEST-P', GETDATE())");
            RenewalResult r = ScpContractRenewal.Apply(_db, q, "RENEWTEST");
            Expect(!r.Done, "Apply after the Oct invoice was stamped -> " + r.Message.Replace("\r\n", " | "));
            Expect(MeterRow(mp) == before, "the meter is unchanged: " + before);
            Expect(Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractRenewal WHERE ContractKey = " + cp)) == 0, "no renewal row written");
        }
        finally
        {
            Exec("DELETE FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocNo IN (N'RENEWTEST-A', N'RENEWTEST-P')");
            W("  test stamps left: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocNo LIKE N'RENEWTEST%'"));
        }
    }

    private static string MeterRow(long mk)
    {
        DataTable t = Q("SELECT MeterTypeCode, ChargesRate, MinimumCharges, RentalMonths, RentalStartDate, Description FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey = " + mk);
        DataRow r = t.Rows[0];
        return r["MeterTypeCode"] + " x " + Convert.ToDecimal(r["ChargesRate"]).ToString("0.####") + " min " + Convert.ToDecimal(r["MinimumCharges"]).ToString("0.##") +
               " N " + r["RentalMonths"] + " from " + (r["RentalStartDate"] == DBNull.Value ? "-" : Convert.ToDateTime(r["RentalStartDate"]).ToString("dd/MM/yyyy")) +
               " '" + r["Description"] + "'";
    }

    // ───────────────────────────── auto-retired -> active again ─────────────────────────────

    private static void Reactivate()
    {
        W("=== E. a contract the expiry auto-retire set inactive: Renew re-activates it (CSSI 3743, put back after)");
        long ck = Ck("CSSI 3743");
        DataTable con = Q("SELECT * FROM dbo.zSCP2_Contract WHERE ContractKey = " + ck);
        DataTable items = Q("SELECT ItemKey, ServiceExpiryDate, ReferenceNo, LastModified FROM dbo.zSCP2_Item WHERE ContractKey = " + ck);
        DataTable meters = Q("SELECT m.ItemMeterKey, m.MeterTypeCode, m.Description, m.ChargesRate, m.MinimumCharges, m.RentalMonths, m.RentalStartDate, m.LastModified " +
                             "FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + ck);
        string sig0 = Sig(ck);
        Guid id = Guid.Empty;
        try
        {
            // what the plug-in's load does to a contract whose expiry month is over
            Exec("UPDATE dbo.zSCP2_Contract SET ServiceExpiryDate = '2026-09-30' WHERE ContractKey = " + ck + "; " +
                 "UPDATE dbo.zSCP2_Contract SET Inactive='Y', InactiveDate=ServiceExpiryDate, InactiveReason='Expired (auto)' " +
                 "WHERE ContractKey = " + ck + " AND Inactive='N' AND ServiceExpiryDate < DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1)");
            RenewalState st = ScpContractRenewal.State(_db, ck, DateTime.Today);
            Expect(st.CanRenew, "auto-retired: Renew shown -- " + st.Why);
            RenewalRequest q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
            Expect(q.AutoRetired, "loaded as auto-retired (" + q.InactiveReason + ")");
            int n = 0;
            foreach (RenewalLine x in q.Lines)
                if (x.HasRental) { n++; x.NewMonths = 24; x.NewMeterType = ScpContractRenewal.SuggestMeterType(_db, x.OldMeterType, 24); x.NewPrice = 99m; }
            q.NewExpiry = ScpContractRenewal.DefaultExpiry(q);
            q.Remark = "RENEWTEST reactivation";
            RenewalCheck c = ScpContractRenewal.Check(_db, q);
            W("  defaults: start " + (q.Lines[0].NewStart.HasValue ? q.Lines[0].NewStart.Value.ToString("dd/MM/yyyy") : "-") + ", type " + q.Lines[0].NewMeterType +
              ", expiry " + q.NewExpiry.Value.ToString("dd/MM/yyyy") + "; check: " + c.Report().Replace("\r\n", " | "));
            RenewalResult r = ScpContractRenewal.Apply(_db, q, "RENEWTEST");
            Expect(r.Done && r.Reactivated, r.Message);
            id = r.RenewalId;
            DataTable after = Q("SELECT Inactive, InactiveReason, ServiceExpiryDate FROM dbo.zSCP2_Contract WHERE ContractKey = " + ck);
            Expect(Convert.ToString(after.Rows[0]["Inactive"]) == "N" && after.Rows[0]["InactiveReason"] == DBNull.Value,
                   "contract active again, expiry " + Convert.ToDateTime(after.Rows[0]["ServiceExpiryDate"]).ToString("dd/MM/yyyy"));
            int rows = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractRenewal WHERE RenewalId = '" + id + "'"));
            int audit = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractAudit WHERE ChangeSetId = '" + id + "'"));
            Expect(rows == n, "renewal rows: " + rows + " (rental meters " + n + "), audit rows: " + audit);
            foreach (DataRow m in meters.Rows) W("  meter " + m["ItemMeterKey"] + ": " + MeterRow(Convert.ToInt64(m["ItemMeterKey"])));
            st = ScpContractRenewal.State(_db, ck, DateTime.Today);
            Expect(!st.CanRenew && st.HasHistory, "after the renewal: Renew hidden, Renewal History shown");
        }
        finally
        {
            DataRow c = con.Rows[0];
            Exec("UPDATE dbo.zSCP2_Contract SET ServiceExpiryDate = " + Lit(c["ServiceExpiryDate"]) + ", Inactive = " + Lit(c["Inactive"]) +
                 ", InactiveDate = " + Lit(c["InactiveDate"]) + ", InactiveReason = " + Lit(c["InactiveReason"]) + ", ReferenceNo = " + Lit(c["ReferenceNo"]) +
                 ", ModifiedBy = " + Lit(c["ModifiedBy"]) + ", LastModified = " + Lit(c["LastModified"]) + " WHERE ContractKey = " + ck);
            foreach (DataRow i in items.Rows)
                Exec("UPDATE dbo.zSCP2_Item SET ServiceExpiryDate = " + Lit(i["ServiceExpiryDate"]) + ", ReferenceNo = " + Lit(i["ReferenceNo"]) +
                     ", LastModified = " + Lit(i["LastModified"]) + " WHERE ItemKey = " + i["ItemKey"]);
            foreach (DataRow m in meters.Rows)
                Exec("UPDATE dbo.zSCP2_ItemMeter SET MeterTypeCode = " + Lit(m["MeterTypeCode"]) + ", Description = " + Lit(m["Description"]) +
                     ", ChargesRate = " + Lit(m["ChargesRate"]) + ", MinimumCharges = " + Lit(m["MinimumCharges"]) + ", RentalMonths = " + Lit(m["RentalMonths"]) +
                     ", RentalStartDate = " + Lit(m["RentalStartDate"]) + ", LastModified = " + Lit(m["LastModified"]) + " WHERE ItemMeterKey = " + m["ItemMeterKey"]);
            if (id != Guid.Empty)
                Exec("DELETE FROM dbo.zSCP2_ContractRenewal WHERE RenewalId = '" + id + "'; DELETE FROM dbo.zSCP2_ContractAudit WHERE ChangeSetId = '" + id + "'");
            Expect(Sig(ck) == sig0, "CSSI 3743 put back exactly as it was");
        }
    }

    /// <summary>Everything about a contract the renewal touches, as one string.</summary>
    private static string Sig(long ck)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (DataRow r in Q("SELECT ServiceExpiryDate, Inactive, InactiveDate, InactiveReason, ReferenceNo, ModifiedBy, LastModified FROM dbo.zSCP2_Contract WHERE ContractKey = " + ck).Rows)
            foreach (object o in r.ItemArray) sb.Append(Lit(o)).Append('|');
        foreach (DataRow r in Q("SELECT ItemKey, ServiceExpiryDate, ReferenceNo, LastModified FROM dbo.zSCP2_Item WHERE ContractKey = " + ck + " ORDER BY ItemKey").Rows)
            foreach (object o in r.ItemArray) sb.Append(Lit(o)).Append('|');
        foreach (DataRow r in Q("SELECT m.ItemMeterKey, m.MeterTypeCode, m.Description, m.ChargesRate, m.MinimumCharges, m.RentalMonths, m.RentalStartDate, m.LastModified " +
                                "FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + ck + " ORDER BY m.ItemMeterKey").Rows)
            foreach (object o in r.ItemArray) sb.Append(Lit(o)).Append('|');
        sb.Append(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractRenewal WHERE ContractKey = " + ck)).Append('|');
        sb.Append(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractAudit WHERE ContractKey = " + ck));
        return sb.ToString();
    }

    private static string Lit(object o)
    {
        if (o == null || o == DBNull.Value) return "NULL";
        if (o is DateTime) return "'" + ((DateTime)o).ToString("yyyy-MM-ddTHH:mm:ss.fffffff") + "'";
        if (o is decimal) return ((decimal)o).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (o is int || o is long) return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        return "N'" + Convert.ToString(o).Replace("'", "''") + "'";
    }

    // ───────────────────────────── what Check warns about (the review's findings) ─────────────────────────────

    private static bool Has(List<string> l, string part) { foreach (string w in l) if (w.Contains(part)) return true; return false; }

    private static void Warnings()
    {
        W("=== G. warnings and refusals added after the review (nothing is saved; the test rule is removed after)");
        long ck = Ck("CSSI 3616");
        RenewalRequest q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        foreach (RenewalLine x in q.Lines) if (x.HasRental) { x.NewMonths = 60; x.NewMeterType = ScpContractRenewal.SuggestMeterType(_db, x.OldMeterType, 60); }
        q.NewExpiry = ScpContractRenewal.DefaultExpiry(q);
        RenewalCheck c = ScpContractRenewal.Check(_db, q, false);
        Expect(Has(c.Warnings, "is NOT ticked"), "CSSI 3616: the copies-only machine left unticked keeps its own expiry -> warned: " + First(c.Warnings, "NOT ticked"));
        long rule = 0;
        try
        {
            rule = Convert.ToInt64(_db.ExecuteScalar("IF DB_NAME() <> N'" + BOOK + "' THROW 50000, 'wrong book', 1; " +
                "INSERT INTO dbo.zSCP2_ContractStrategyRule (ContractKey, Seq, RuleKind, FreeMonths, Remark) OUTPUT INSERTED.ContractRuleKey " +
                "VALUES (" + ck + ", 99, 'RENTAL-FREE-N', 2, N'RENEWTEST')"));
            c = ScpContractRenewal.Check(_db, q, false);
            Expect(Has(c.Warnings, "FREE again"), "a RENTAL-FREE-N rule (2 months) on the contract -> warned: " + First(c.Warnings, "FREE again"));
        }
        finally
        {
            Exec("DELETE FROM dbo.zSCP2_ContractStrategyRule WHERE Remark = N'RENEWTEST' AND ContractKey = " + ck);
            W("  test rule removed: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractStrategyRule WHERE Remark = N'RENEWTEST'") + " left");
        }
        q.NewExpiry = new DateTime(2026, 9, 30);
        c = ScpContractRenewal.Check(_db, q, false);
        Expect(!c.Ok && Errors(c).Contains("already over"), "a new expiry already over (30/09/2026) -> REFUSED: " + First(c.Errors, "already over"));
        // in advance, no plug-in bill yet: next invoice Nov 2026 pays Dec -- a start of Nov would never be billed
        long cp = Ck("CSSI 3907");
        RenewalRequest p2;
        c = TryStart(cp, FirstRentalMeter(cp), new DateTime(2026, 11, 1), out p2);
        Expect(Has(c.Warnings, "NEVER be billed"), "in advance, next invoice NOV 2026, start 1/11/2026 -> warned: " + First(c.Warnings, "NEVER"));
        c = TryStart(cp, FirstRentalMeter(cp), new DateTime(2026, 12, 1), out p2);
        Expect(!Has(c.Warnings, "NEVER be billed") && !Has(c.Warnings, "either term"), "start 1/12/2026 -> no lost month, no gap");
        // renewing before the old term's last month is billed: the default start (after the old term) leaves DEC 2026 to nobody
        c = TryStart(cp, FirstRentalMeter(cp), new DateTime(2027, 1, 1), out p2);
        Expect(Has(c.Warnings, "either term"), "in advance, old term to DEC 2026, next invoice NOV 2026, start 1/1/2027 -> warned: " + First(c.Warnings, "either term"));
        // a start that is not the 1st: the term still ends at the end of month N
        c = TryStart(cp, FirstRentalMeter(cp), new DateTime(2026, 12, 15), out p2);
        RenewalLine l15 = null; foreach (RenewalLine x in p2.Lines) if (x.Tick) l15 = x;
        Expect(l15 != null && l15.NewEnd.HasValue && l15.NewEnd.Value == new DateTime(2029, 11, 30),
               "start 15/12/2026 x 36 ends " + (l15 != null && l15.NewEnd.HasValue ? l15.NewEnd.Value.ToString("dd/MM/yyyy") : "-") + " (end of month 36, not 14/12/2029)");
    }

    private static string First(List<string> l, string part) { foreach (string w in l) if (w.Contains(part)) return w; return "(none)"; }

    // ───────────────────────────── the real October invoice of 00003208 ─────────────────────────────

    private static void Doc()
    {
        long ck = Ck("CSSI 00003208");
        W("=== F. CSSI 00003208 after the renewal");
        RenewalState st = ScpContractRenewal.State(_db, ck, DateTime.Today);
        Expect(!st.CanRenew && st.HasHistory, "Renew hidden, Renewal History shown" + (st.Why.Length > 0 ? " (" + st.Why + ")" : ""));
        foreach (DataRow r in ScpContractRenewal.History(_db, ck).Rows)
            W("  history: " + r["Machine"] + " | " + r["Meter"] + " | " + Convert.ToDecimal(r["Old Price"]).ToString("0.##") + " -> " + Convert.ToDecimal(r["New Price"]).ToString("0.##") +
              " | N " + r["Old N"] + " -> " + r["New N"] + " | start " + D(r["Old Start"]) + " -> " + D(r["New Start"]) + " | expiry " + D(r["Old Expiry"]) + " -> " + D(r["New Expiry"]) +
              " | machine expiry " + D(r["Old Machine Expiry"]) + " -> " + D(r["New Machine Expiry"]) + " | by " + r["By"] + " | " + r["Remark"]);
        foreach (DataRow r in Q("SELECT FieldName, OldValue, NewValue, ChangeSource, ChangedBy FROM dbo.zSCP2_ContractAudit WHERE ContractKey = " + ck + " AND ChangeSource = 'RENEWAL' ORDER BY AuditKey").Rows)
            W("  audit: " + r["FieldName"] + " " + r["OldValue"] + " -> " + r["NewValue"]);

        // the machine's readings in memory, as the replay does (V8 Sep -> Oct)
        Dictionary<long, decimal?[]> rd = new Dictionary<long, decimal?[]>();
        using (SqlConnection cn = new SqlConnection(MIG))
        {
            cn.Open();
            using (SqlCommand cmd = new SqlCommand("SELECT k.new_key, r.prev_reading, r.curr_reading FROM dbo.stg_replay r " +
                                                 "JOIN dbo.map_keys_AED_ATPNEW k ON k.kind = 'M' AND k.old_key = r.ItemMeterKey", cn))
            using (SqlDataReader x = cmd.ExecuteReader())
                while (x.Read())
                    rd[x.GetInt64(0)] = new decimal?[] { x.IsDBNull(1) ? (decimal?)null : x.GetDecimal(1), x.IsDBNull(2) ? (decimal?)null : x.GetDecimal(2) };
        }
        HashSet<long> entriesBefore = new HashSet<long>();
        foreach (DataRow r in Q("SELECT e.EntryKey FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                                "JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + ck).Rows)
            entriesBefore.Add(Convert.ToInt64(r["EntryKey"]));

        Dictionary<string, List<decimal[]>> ladders;
        DataTable rows = ScpBillingRows.ForContract(_db, ck, Y, M, out ladders);
        List<DataRow> visible = new List<DataRow>(), read = new List<DataRow>();
        foreach (DataRow r in rows.Rows)
        {
            bool flat = r["IsFlat"] != DBNull.Value && Convert.ToBoolean(r["IsFlat"]);
            long mk = Convert.ToInt64(r["ItemMeterKey"]);
            decimal?[] v;
            if (!flat && rd.TryGetValue(mk, out v) && v[1].HasValue && v[1].Value > 0m)
            {
                if (v[0].HasValue) r["LastReading"] = v[0].Value;
                r["CurrentReading"] = v[1].Value;
                r["LastReadDate"] = new DateTime(Y, M - 1, 30);
                r["LastAuditDate"] = new DateTime(Y, M, 25);
                r["EntrySource"] = "MANUAL";
                read.Add(r);
            }
            r["Sel"] = true;
            visible.Add(r);
        }
        ScpBillingRows.ApplyOpenWaives(_db, rows, Y, M);
        foreach (DataRow r in read) ScpBillingRows.Recalc(r, ladders, Y, M);
        int already; Dictionary<long, string> snaps; string bt, bm;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(_db, rows, visible, ladders, Y, M,
            ScpBillingRows.GroupingMode(_db), out already, out snaps, out bt, out bm);
        if (jobs == null) { Expect(false, "Build refused: " + bt + " " + bm); return; }
        W("=== G. the real October invoice (MeterInvoiceGenerator, saved on the copy)");
        MeterInvoiceGenerator gen = new MeterInvoiceGenerator(_db, new DateTime(Y, M, 28), new DateTime(Y, M, 25), Y, M, snaps);
        gen.Run(new List<MeterInvoiceGenerator.InvoiceJob>(jobs.Values), null, null);
        W("  created " + string.Join(", ", gen.CreatedDocNos.ToArray()) + "; failed " + gen.Failed + " " + string.Join(" | ", gen.ErrorLog.ToArray()));
        Expect(gen.CreatedDocNos.Count == 1 && gen.Failed == 0, "one invoice");
        if (gen.CreatedDocNos.Count == 0) return;
        string docNo = gen.CreatedDocNos[0];
        DataTable iv = Q("SELECT DocKey, DocNo, CONVERT(varchar(10), DocDate, 103) AS DocDate, DebtorCode, Ref, NetTotal, Tax, Total FROM dbo.IV WHERE DocNo = N'" + docNo + "'");
        long dk = Convert.ToInt64(iv.Rows[0]["DocKey"]);
        W("  " + iv.Rows[0]["DocNo"] + " | " + iv.Rows[0]["DocDate"] + " | " + iv.Rows[0]["DebtorCode"] + " | Ref " + iv.Rows[0]["Ref"] + " | net " +
          Convert.ToDecimal(iv.Rows[0]["NetTotal"]).ToString("n2") + " | tax " + Convert.ToDecimal(iv.Rows[0]["Tax"]).ToString("n2") + " | total " + Convert.ToDecimal(iv.Rows[0]["Total"]).ToString("n2"));
        decimal rent = 0m, bk = 0m, cl = 0m; string rentDesc = "", rentTax = "", rentAcc = "", rentItem = "";
        foreach (DataRow r in Q("SELECT Seq, ISNULL(ItemCode,'') AS ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode, Tax, ISNULL(AccNo,'') AS AccNo " +
                                "FROM dbo.IVDTL WHERE DocKey = " + dk + " ORDER BY Seq").Rows)
        {
            string ic = Convert.ToString(r["ItemCode"]);
            W("    " + ic.PadRight(6) + " | " + Convert.ToString(r["Description"]).PadRight(44) + " | " +
              (ic.Length > 0 ? Convert.ToDecimal(r["Qty"]).ToString("0.##") + " x " + Convert.ToDecimal(r["UnitPrice"]).ToString("0.####") + " = " +
               Convert.ToDecimal(r["SubTotal"]).ToString("n2") + " | " + r["TaxCode"] + " " + Convert.ToDecimal(r["Tax"]).ToString("n2") + " | " + r["AccNo"] : ""));
            if (ic.StartsWith("RA_")) { rent += Convert.ToDecimal(r["SubTotal"]); rentDesc = Convert.ToString(r["Description"]); rentTax = Convert.ToString(r["TaxCode"]); rentAcc = Convert.ToString(r["AccNo"]); rentItem = ic; }
            if (ic == "MR_BK") bk += Convert.ToDecimal(r["SubTotal"]);
            if (ic == "MR_CL") cl += Convert.ToDecimal(r["SubTotal"]);
        }
        Expect(rent == 150m && rentItem == "RA_60" && rentDesc.Contains("(1/60)") && rentTax == "SV-6",
               "rental " + rentItem + " '" + rentDesc + "' " + rent.ToString("n2") + " " + rentTax + " " + rentAcc + " (Master Accounting MR2610.1033: RA-60MTH MONTHLY RENTAL (1/60) 150.00 SV-6)");
        Expect(bk == 20.13m && cl == 92.40m, "BK " + bk.ToString("n2") + " / CL " + cl.ToString("n2") + " (Master Accounting 20.13 / 92.40)");
        int stamps = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocKey = " + dk));
        W("  stamps " + stamps + ", meter trans " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk) +
          " (rental row's type: " + _db.ExecuteScalar("SELECT MAX(MeterTypeCode) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk + " AND MeterTypeCode LIKE 'RA%'") + ")" +
          ", reading log " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterReadingLog WHERE DocNo = N'" + docNo + "'") +
          ", contract snapshot " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractSnapshot WHERE InvoiceDocKey = " + dk));
        Expect(stamps == 3, "3 meters stamped for Oct 2026");

        W("=== H. a second renewal now, against the REAL stamps (check only)");
        RenewalRequest q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        RenewalLine line = null;
        foreach (RenewalLine x in q.Lines) if (x.HasRental) line = x;
        W("  loaded: " + line.OldMeterType + " x " + line.OldPrice + " (" + line.OldMonths + ") billed up to " + ScpContractRenewal.MonthLabel(line.LastBilledPeriod) +
          " by " + line.LastBilledDocNo + ", paid up to " + ScpContractRenewal.MonthLabel(line.PaidUpTo) + "; default start " +
          (line.NewStart.HasValue ? line.NewStart.Value.ToString("dd/MM/yyyy") : "-") + ", next invoice " + ScpContractRenewal.MonthLabel(q.PreviewYear * 100 + q.PreviewMonth));
        line.Tick = true; line.NewStart = new DateTime(2026, 11, 1); q.NewExpiry = ScpContractRenewal.DefaultExpiry(q);
        RenewalCheck c = ScpContractRenewal.Check(_db, q, false);
        Expect(!c.Ok, "start 1/11/2026 (the Oct invoice paid Nov in advance) -> REFUSED: " + Errors(c));
        line.NewStart = new DateTime(2026, 12, 1); q.NewExpiry = ScpContractRenewal.DefaultExpiry(q);
        q.PreviewYear = 2026; q.PreviewMonth = 11;
        c = ScpContractRenewal.Check(_db, q, true);
        Expect(c.Ok, "start 1/12/2026 -> allowed; preview " + c.PreviewText().Replace("\r\n", " | "));

        W("=== I. delete the invoice (ScpInvoiceDelete) -> stamps released");
        ScpDeleteResult res = ScpInvoiceDelete.Delete(_db, ScpInvoiceDelete.ByDocNo(_db, new List<string> { docNo }), false);
        W("  " + res.Summary.Replace("\r\n", " / "));
        ScpBillingRows.ReconcileDeletedInvoices(_db);
        int left = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.IV WHERE DocKey = " + dk));
        int st2 = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocKey = " + dk));
        int tr = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk));
        int oct = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                  "JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + ck + " AND e.PeriodYear = 2026 AND e.PeriodMonth = 10 " +
                  "AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '')"));
        Expect(left == 0 && st2 == 0 && tr == 0 && oct == 0, "invoice left " + left + ", stamps left " + st2 + ", meter trans left " + tr + ", Oct 2026 still stamped " + oct);
        q = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        foreach (RenewalLine x in q.Lines) if (x.HasRental) line = x;
        Expect(line.LastBilledPeriod == 0, "the meter reads as not billed again (billed up to " + ScpContractRenewal.MonthLabel(line.LastBilledPeriod) + ")");
        // the staged rows the generator wrote for this test, so the copy is as it was for the replay
        List<string> extra = new List<string>();
        foreach (DataRow r in Q("SELECT e.EntryKey FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                                "JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + ck + " AND e.InvoicedDocKey IS NULL AND ISNULL(e.InvoicedDocNo,'') = ''").Rows)
            if (!entriesBefore.Contains(Convert.ToInt64(r["EntryKey"]))) extra.Add(Convert.ToString(r["EntryKey"]));
        if (extra.Count > 0) Exec("DELETE FROM dbo.zSCP2_MeterEntry WHERE EntryKey IN (" + string.Join(",", extra.ToArray()) + ")");
        W("  staged rows the test left, removed: " + extra.Count);
    }

    private static string D(object o) { return o == null || o == DBNull.Value ? "-" : Convert.ToDateTime(o).ToString("dd/MM/yyyy"); }
}
