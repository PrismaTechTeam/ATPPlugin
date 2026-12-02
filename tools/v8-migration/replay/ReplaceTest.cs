using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes;

/// <summary>
/// Replace Machine tests (27/11), on the copy AED_ATPNEW_REPLAYRM ONLY (it refuses any other book):
///   pair    the migrated pair CSSI 00001292 -> 00003208 (phase 3 step 07): the link, what each month loads (ForContract,
///           Meter Invoice Run, Meter Reading, PUMS fetch rule), Renew still fine, the refusals.
///   mid     a replace done MID-MONTH through ScpMachineReplace.Apply (an existing contract-less test machine replaces
///           CSSI 00000038 on 15/11/2026): November's REAL invoice (saved) has the old machine's final copies + its
///           rental; December has the new machine only, its rental the next n/N, ONE month in advance, its copies from
///           its own initial reading; deleting the November invoice releases its stamps; the conflict / chain refusals.
///   consol  throw-away Rental Consolidation carry-over: a new test machine replaces CSSI 00003205 (PPD SEGAMAT) on
///           15/10/2026 -- the member moves with its line text and position, October's consolidated line still has the
///           old machine's rental, November's the new one's.
///   form    the contract screen and the dialog, offscreen (a real AutoCount session, nothing saved): the button, the
///           grid's colours and texts, the dialog's check; PNGs next to the exe.
/// mid / consol / form CHANGE the copy: take a COPY_ONLY backup first and restore it afterwards. mid saves an invoice:
/// run the eval-licence counter loop (DB_NAME() guard on the copy) beside it.
/// Build: csc /platform:x64 /target:exe /out:replacetest.exe /r:&lt;bin\RM&gt;\ServiceContractPhotocopier.dll /r:AutoCount*.dll
///        /r:DevExpress.XtraEditors.v22.2 / XtraGrid / Utils / XtraBars /r:System.Windows.Forms.dll /r:System.Drawing.dll
/// </summary>
internal static class ReplaceTest
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("REPLAY_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\RM";
    private const string BOOK = "AED_ATPNEW_REPLAYRM";
    private static readonly string OUT = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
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
        try { return Run(args.Length > 0 ? args[0] : "pair"); }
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
        Assembly plug = typeof(ScpMachineReplace).Assembly;
        plug.GetType("ServiceContractPhotocopier.Classes.PluginMain").GetMethod("RegisterAccessRights", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        AutoCount.Authentication.UserSession.CurrentUserSession.AccessRight.RefreshCache();
        W("book " + actual + ", plug-in " + plug.Location + ", today " + DateTime.Today.ToString("dd/MM/yyyy") +
          ", REPLACE MACHINE right " + ScpMachineReplace.CanReplaceRight());
        if (what == "pair") Pair();
        else if (what == "mid") Mid();
        else if (what == "consol") Consol();
        else if (what == "form") FormTest();
        else if (what == "accrual") Accrual();
        W(_fail == 0 ? "ALL CHECKS PASSED" : _fail + " CHECK(S) FAILED");
        return _fail == 0 ? 0 : 1;
    }

    private static void W(string s) { Console.WriteLine(s); }

    private static void Expect(bool ok, string what)
    {
        W("  [" + (ok ? "ok" : "FAIL") + "] " + what);
        if (!ok) _fail++;
    }

    private static void Exec(string sql) { _db.ExecuteNonQuery("IF DB_NAME() <> N'" + BOOK + "' THROW 50000, 'wrong book', 1; " + sql); }
    private static DataTable Q(string sql) { return _db.GetDataTable(sql, false); }
    private static long L(object o) { return o == null || o == DBNull.Value ? 0L : Convert.ToInt64(o); }
    private static long Ck(string no) { return L(_db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = ?", no)); }
    private static long Ik(string no) { return L(_db.ExecuteScalar("SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = ?", no)); }
    private static string D(object o) { return o == null || o == DBNull.Value ? "-" : Convert.ToDateTime(o).ToString("dd/MM/yyyy"); }

    /// <summary>The machines (ItemKey) that have rows in a load.</summary>
    private static HashSet<long> Items(DataTable t)
    {
        HashSet<long> s = new HashSet<long>();
        if (t != null) foreach (DataRow r in t.Rows) s.Add(L(r["ItemKey"]));
        return s;
    }

    private static DataTable ForContract(long ck, int y, int m)
    {
        Dictionary<string, List<decimal[]>> ladders;
        return ScpBillingRows.ForContract(_db, ck, y, m, out ladders);
    }

    /// <summary>Meter Reading's load (its own inactive filter, the replacement rule included).</summary>
    private static DataTable MeterReading(long ck, int y, int m)
    {
        Dictionary<string, List<decimal[]>> ladders;
        return ScpBillingRows.Load(_db, y, m, ScpMachineReplace.LiveItemSql(_db, "i", y, m) + " AND c.Inactive='N'", "",
                                   " AND c.ContractKey = " + ck + " ", "", out ladders);
    }

    private static DataTable InvoiceRun(long ck, int y, int m)
    {
        Dictionary<string, List<decimal[]>> ladders;
        return ScpInvoiceRun.LoadRows(_db, y, m, 28, true, "", new List<long> { ck }, out ladders);
    }

    /// <summary>The PUMS auto-fetch's machines for a period (the same two rules ScpAutoFetchService ANDs in).</summary>
    private static HashSet<long> Fetch(long ck, int y, int m)
    {
        HashSet<long> s = new HashSet<long>();
        foreach (DataRow r in Q("SELECT DISTINCT i.ItemKey FROM dbo.zSCP2_ItemMeter mm JOIN dbo.zSCP2_Item i ON i.ItemKey = mm.ItemKey " +
                                "JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE mm.MeterRole IN ('BK','CL') AND " +
                                ScpMachineReplace.LiveItemSql(_db, "i", y, m) + " AND c.Inactive='N' AND " + ScpMachineReplace.WindowSql(_db, "i", y, m) +
                                " AND c.ContractKey = " + ck).Rows)
            s.Add(L(r["ItemKey"]));
        return s;
    }

    private static string Rows(DataTable t)
    {
        List<string> l = new List<string>();
        foreach (DataRow r in t.Rows)
            l.Add(r["ServiceItemNo"] + " " + r["MeterType"] + (Convert.ToInt32(r["RentalToN"]) > 0 ? " " + r["RentalFromN"] + "-" + r["RentalToN"] + "/" + r["RentalMonths"] +
                  " due " + r["RentalMonthsDue"] : "") + " last " + Convert.ToDecimal(r["LastReading"]).ToString("0") + " (" + D(r["LastReadDate"]) + ")");
        return string.Join(" | ", l.ToArray());
    }

    // ───────────────────────────── the migrated pair ─────────────────────────────

    private static void Pair()
    {
        long ck = Ck("CSSI 00003208"), oldK = Ik("CSSI 00001292"), newK = Ik("CSSI 00003208");
        W("=== A. the link (phase 3 step 07)");
        List<MachineReplaceLink> links = ScpMachineReplace.Links(_db, ck);
        Expect(links.Count == 1 && links[0].OldItemKey == oldK && links[0].NewItemKey == newK && links[0].ReplacedDate == new DateTime(2026, 6, 19),
               "1 link: " + (links.Count > 0 ? ScpMachineReplace.OldText(links[0]) + " | " + ScpMachineReplace.NewText(links[0]) : "-"));
        DataRow o = Q("SELECT Inactive, InactiveDate, InactiveReason, Pos, ContractKey FROM dbo.zSCP2_Item WHERE ItemKey = " + oldK).Rows[0];
        DataRow n = Q("SELECT Inactive, ReplacesItemKey, ReplacedDate, Pos FROM dbo.zSCP2_Item WHERE ItemKey = " + newK).Rows[0];
        Expect(Convert.ToString(o["Inactive"]) == "Y" && D(o["InactiveDate"]) == "19/06/2026" && Convert.ToString(o["InactiveReason"]) == "Replaced by CSSI 00003208"
               && L(o["ContractKey"]) == ck && Convert.ToInt32(o["Pos"]) < Convert.ToInt32(n["Pos"]),
               "old: inactive from " + D(o["InactiveDate"]) + " '" + o["InactiveReason"] + "', Pos " + o["Pos"] + " right above the new one (Pos " + n["Pos"] + ")");
        W("  old machine's meters: " + Q("SELECT COUNT(*) AS n FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + oldK).Rows[0]["n"] +
          ", its last readings: " + Q("SELECT STRING_AGG(MeterTypeCode + ' ' + CAST(CAST(MeterTransReading AS int) AS varchar) + ' ' + CONVERT(varchar(10), MeterTransDate, 103), ', ') AS s FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = " + oldK).Rows[0]["s"]);

        W("=== B. what each month bills (ForContract = the replay / Calculation Test / Renew preview)");
        int[][] months = { new int[] { 2026, 6 }, new int[] { 2026, 7 }, new int[] { 2026, 10 }, new int[] { 2026, 11 } };
        foreach (int[] p in months)
        {
            HashSet<long> fc = Items(ForContract(ck, p[0], p[1])), mr = Items(MeterReading(ck, p[0], p[1])), ir = Items(InvoiceRun(ck, p[0], p[1])), pf = Fetch(ck, p[0], p[1]);
            bool june = p[1] == 6;
            Expect(fc.Contains(oldK) == june && mr.Contains(oldK) == june && ir.Contains(oldK) == june && pf.Contains(oldK) == june,
                   p[0] + "-" + p[1].ToString("00") + ": old machine " + (june ? "billed (its last month)" : "not billed") +
                   " -- ForContract " + fc.Contains(oldK) + ", Meter Reading " + mr.Contains(oldK) + ", Meter Invoice Run " + ir.Contains(oldK) + ", PUMS fetch " + pf.Contains(oldK));
            Expect(fc.Contains(newK) == !june && mr.Contains(newK) == !june && ir.Contains(newK) == !june && pf.Contains(newK) == !june,
                   p[0] + "-" + p[1].ToString("00") + ": new machine " + (june ? "not billed yet" : "billed") +
                   " -- ForContract " + fc.Contains(newK) + ", Meter Reading " + mr.Contains(newK) + ", Meter Invoice Run " + ir.Contains(newK) + ", PUMS fetch " + pf.Contains(newK));
        }
        DataTable jun = ForContract(ck, 2026, 6);
        W("  June rows: " + Rows(jun));
        bool rent34 = false;
        foreach (DataRow r in jun.Rows) if (L(r["ItemKey"]) == oldK && Convert.ToInt32(r["RentalToN"]) == 34) rent34 = true;
        Expect(rent34, "June: the old machine's rental is 34/36 (JUL 2026, in advance) -- as Master Accounting's MR2606.0923");
        W("  October rows: " + Rows(ForContract(ck, 2026, 10)));

        W("=== C. Renew still fine on the renewed new machine");
        RenewalState st = ScpContractRenewal.State(_db, ck, DateTime.Today);
        RenewalRequest rq = ScpContractRenewal.Load(_db, ck, DateTime.Today);
        bool oldListed = false;
        foreach (RenewalLine x in rq.Lines) if (x.ItemKey == oldK) oldListed = true;
        Expect(!st.CanRenew && st.HasHistory && !oldListed && rq.Lines.Count == 1,
               "Renew hidden, history kept (" + ScpContractRenewal.History(_db, ck).Rows.Count + " row), the replaced machine not offered (lines " + rq.Lines.Count + ")");

        W("=== D. the refusals");
        ReplaceRequest q = ScpMachineReplace.Load(_db, ck, oldK);
        q.ReplaceDate = new DateTime(2026, 12, 1); q.NewSerial = "TESTXX01";
        Expect(Has(ScpMachineReplace.Check(_db, q).Errors, "already inactive"), "replacing the inactive old machine: refused");
        q = ScpMachineReplace.Load(_db, ck, newK);
        q.ReplaceDate = new DateTime(2026, 6, 25); q.NewSerial = "TESTXX01";
        Expect(Has(ScpMachineReplace.Check(_db, q).Errors, "only took over on 19/06/2026"), "replacing the new machine in its own first month: refused");
        q.ReplaceDate = new DateTime(2026, 12, 1); q.NewSerial = "2KF01014";
        Expect(Has(ScpMachineReplace.Check(_db, q).Errors, "same serial"), "the same serial as the old: refused");
        string other = Convert.ToString(_db.ExecuteScalar("SELECT TOP 1 SerialNumber FROM dbo.zSCP2_Item WHERE Inactive='N' AND SerialNumber <> '' AND ItemKey <> " + newK + " ORDER BY ItemKey"));
        q.NewSerial = other;
        Expect(Has(ScpMachineReplace.Check(_db, q).Errors, "already on active machine"), "a serial another active machine carries (" + other + "): refused");
        q.NewSerial = "TESTXX01"; q.NewServiceItemNo = "CSSI 00000038";
        Expect(Has(ScpMachineReplace.Check(_db, q).Errors, "already exists"), "a CSSI number that exists: refused");
        q.NewServiceItemNo = ""; q.ReplaceDate = new DateTime(2023, 9, 1);
        Expect(ScpMachineReplace.Check(_db, q).Errors.Count > 0, "a date before the machine started: refused");
        W("=== E. the billing day decides the old machine's last period");
        long ck614 = Ck("CSSI 00000614"), it614 = Ik("CSSI 00000614");
        ReplaceRequest q614 = ScpMachineReplace.Load(_db, ck614, it614);
        q614.ReplaceDate = new DateTime(2026, 12, 19); q614.NewSerial = "TESTXX614";
        ReplaceCheckResult c614 = ScpMachineReplace.Check(_db, q614);
        Expect(q614.OldBillingDay == 1 && c614.Ok && c614.Plan.Count > 0 && c614.Plan[0].StartsWith("JAN 2027:") && c614.Plan[1].StartsWith("From FEB 2027:"),
               "CSSI 00000614 (billing day " + q614.OldBillingDay + "), swap 19/12/2026: DEC's invoice went out on 1/12, so the old machine's final copies go on JAN 2027 and the new one bills from FEB 2027 -- " +
               (c614.Plan.Count > 1 ? c614.Plan[0] + " | " + c614.Plan[1] : c614.Text()));
        q614.ReplaceDate = new DateTime(2026, 12, 1);
        c614 = ScpMachineReplace.Check(_db, q614);
        Expect(c614.Ok && c614.Plan[0].StartsWith("DEC 2026:"), "the same machine swapped ON its billing day (1/12/2026): DEC 2026 is its last -- " + c614.Plan[0]);
        q.ReplaceDate = new DateTime(2026, 12, 1);
        ReplaceCheckResult okc = ScpMachineReplace.Check(_db, q);
        Expect(okc.Ok, "a later replacement of the new machine (01/12/2026, a new serial) would be allowed:\r\n    " + okc.Text().Replace("\r\n", "\r\n    "));
    }

    private static bool Has(List<string> l, string part) { foreach (string w in l) if (w.Contains(part)) return true; return false; }

    // ───────────────────────────── mid-month, with real invoices ─────────────────────────────

    private static void Mid()
    {
        const string NO = "CSSI 00000038";
        long ck = Ck(NO), oldK = Ik(NO);
        W("=== M1. a contract-less test machine (no history) to take " + NO + "'s place");
        Exec("IF NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item WHERE ServiceItemNo = N'CSSI TESTRM-0001') " +
             "INSERT INTO dbo.zSCP2_Item (ContractKey, ServiceItemNo, SerialNumber, Description, ItemCode, Inactive, Pos) " +
             "VALUES (NULL, N'CSSI TESTRM-0001', N'TESTRM0001', N'Replace Machine test (existing machine, no contract)', N'iR-ADV C5535i', 'N', 0)");
        long fixK = Ik("CSSI TESTRM-0001");
        Expect(fixK > 0, "test machine CSSI TESTRM-0001 key " + fixK);

        W("=== M2. replace " + NO + " on 15/11/2026 (mid-month) through ScpMachineReplace");
        ReplaceRequest q = ScpMachineReplace.Load(_db, ck, oldK);
        q.ReplaceDate = new DateTime(2026, 11, 15);
        q.NewItemKey = fixK;
        q.NewRefNo = "";
        q.Remark = "ReplaceTest mid-month";
        q.User = "TEST";
        foreach (ReplaceMeterLine x in q.Meters) if (x.IsRead) x.NewInitialReading = x.MeterRole == "BK" ? 5m : 2m;
        ReplaceCheckResult ck1 = ScpMachineReplace.Check(_db, q);
        W("  " + ck1.Text().Replace("\r\n", "\r\n  "));
        Expect(ck1.Ok, "check passes");
        ReplaceResult res = ScpMachineReplace.Apply(_db, q);
        foreach (string s in res.Done) W("  done: " + s);
        long newK = res.NewItemKey;
        Expect(newK == fixK, "the existing machine took the place (key " + newK + ")");
        DataRow o = Q("SELECT Inactive, InactiveDate, InactiveReason, Pos FROM dbo.zSCP2_Item WHERE ItemKey = " + oldK).Rows[0];
        DataRow n = Q("SELECT ContractKey, Inactive, ReplacesItemKey, ReplacedDate, Pos, BillGroupCode, LineGroupCode, MergeGroupCode, DelBranchCode, ReferenceNo, ServiceStartDate, ServiceExpiryDate FROM dbo.zSCP2_Item WHERE ItemKey = " + newK).Rows[0];
        DataRow oc = Q("SELECT BillGroupCode, LineGroupCode, MergeGroupCode, DelBranchCode, ReferenceNo, ServiceStartDate, ServiceExpiryDate FROM dbo.zSCP2_Item WHERE ItemKey = " + oldK).Rows[0];
        Expect(Convert.ToString(o["Inactive"]) == "Y" && D(o["InactiveDate"]) == "15/11/2026" && L(n["ContractKey"]) == ck && L(n["ReplacesItemKey"]) == oldK &&
               D(n["ReplacedDate"]) == "15/11/2026" && Convert.ToInt32(n["Pos"]) == Convert.ToInt32(o["Pos"]) + 1,
               "old inactive from 15/11/2026 (" + o["InactiveReason"] + "), new below it (Pos " + o["Pos"] + " / " + n["Pos"] + ") with the link");
        bool same = true;
        foreach (string c in new string[] { "BillGroupCode", "LineGroupCode", "MergeGroupCode", "DelBranchCode", "ReferenceNo", "ServiceStartDate", "ServiceExpiryDate" })
            if (Convert.ToString(n[c]) != Convert.ToString(oc[c])) { same = false; W("  differs: " + c + " " + oc[c] + " -> " + n[c]); }
        Expect(same, "carried over: line label, bill / merge group, branch, Ref No, start, expiry");
        DataTable om = Q("SELECT MeterTypeCode, MeterRole, ChargesRate, MinimumCharges, FOCQty, RebateQtyInPercent, MeterMultiPriceCode, RentalStartDate, RentalMonths, RentalBasis, InitialReading FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + oldK + " ORDER BY ItemMeterKey");
        DataTable nm = Q("SELECT MeterTypeCode, MeterRole, ChargesRate, MinimumCharges, FOCQty, RebateQtyInPercent, MeterMultiPriceCode, RentalStartDate, RentalMonths, RentalBasis, InitialReading FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + newK + " ORDER BY ItemMeterKey");
        bool mok = om.Rows.Count == nm.Rows.Count;
        for (int i = 0; mok && i < om.Rows.Count; i++)
            for (int c = 0; c < om.Columns.Count - 1; c++)
                if (Convert.ToString(om.Rows[i][c]) != Convert.ToString(nm.Rows[i][c])) { mok = false; W("  meter differs: " + om.Columns[c].ColumnName); }
        Expect(mok, "the " + nm.Rows.Count + " meters carried over (type, role, rate, minimum, FOC, rebate, ladder, rental start, N, basis)");
        W("  new meters: " + Q("SELECT STRING_AGG(MeterTypeCode + ' init ' + CAST(CAST(InitialReading AS int) AS varchar), ', ') AS s FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + newK).Rows[0]["s"] +
          "; opening readings: " + Q("SELECT STRING_AGG(MeterTypeCode + ' ' + CAST(CAST(MeterTransReading AS int) AS varchar) + ' ' + CONVERT(varchar(10), MeterTransDate, 103), ', ') AS s FROM dbo.zSCP_MeterTrans WHERE ServiceItemKey = " + newK).Rows[0]["s"]);
        W("  audit: " + Q("SELECT COUNT(*) AS n FROM dbo.zSCP2_ContractAudit WHERE ChangeSource = 'REPLACE' AND ChangeSetId = '" + res.ChangeSet + "'").Rows[0]["n"] + " rows (REPLACE)");

        W("=== M3. November (the replace month): the old machine bills its final copies and its rental; the new one nothing");
        DataTable nov = ForContract(ck, 2026, 11);
        W("  rows: " + Rows(nov));
        Expect(Items(nov).Contains(oldK) && !Items(nov).Contains(newK), "ForContract Nov: old only");
        Expect(Items(InvoiceRun(ck, 2026, 11)).Contains(oldK) && !Items(InvoiceRun(ck, 2026, 11)).Contains(newK), "Meter Invoice Run Nov: old only");
        Expect(Items(MeterReading(ck, 2026, 11)).Contains(oldK) && !Items(MeterReading(ck, 2026, 11)).Contains(newK), "Meter Reading Nov: old only (its final reading is keyed there)");
        Expect(Fetch(ck, 2026, 11).Contains(oldK) && !Fetch(ck, 2026, 11).Contains(newK), "PUMS fetch Nov: old serial only");
        string novDoc = BillAndSave(ck, 2026, 11, nov, new DateTime(2026, 11, 15), 2500m, 40m);   // BK FOC 2,000 -> 500 billed
        if (novDoc == null) return;
        long dk = L(_db.ExecuteScalar("SELECT DocKey FROM dbo.IV WHERE DocNo = ?", novDoc));
        decimal rent = 0, bk = 0, cl = 0; string rentDesc = "";
        foreach (DataRow r in Q("SELECT ISNULL(ItemCode,'') AS ItemCode, Description, Qty, UnitPrice, SubTotal FROM dbo.IVDTL WHERE DocKey = " + dk + " ORDER BY Seq").Rows)
        {
            string ic = Convert.ToString(r["ItemCode"]);
            W("    " + ic.PadRight(6) + " | " + Convert.ToString(r["Description"]) + (ic.Length > 0 ? " | " + Convert.ToDecimal(r["Qty"]).ToString("0.##") + " x " + Convert.ToDecimal(r["UnitPrice"]).ToString("0.####") + " = " + Convert.ToDecimal(r["SubTotal"]).ToString("n2") : ""));
            if (ic.StartsWith("RA_")) { rent += Convert.ToDecimal(r["SubTotal"]); rentDesc = Convert.ToString(r["Description"]); }
            if (ic == "MR_BK") bk += Convert.ToDecimal(r["SubTotal"]);
            if (ic == "MR_CL") cl += Convert.ToDecimal(r["SubTotal"]);
        }
        Expect(rent == 150m && rentDesc.Contains("(47/60)") && bk == 15m && cl == 18m,
               novDoc + ": old machine's final copies BK 2,500 - FOC 2,000 = 500 x 0.03 = " + bk.ToString("n2") + ", CL 40 x 0.45 = " + cl.ToString("n2") + ", rental '" + rentDesc + "' " + rent.ToString("n2"));
        int stamps = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE e.InvoicedDocKey = " + dk + " AND m.ItemKey = " + oldK));
        Expect(stamps == 3, "3 of the old machine's meters stamped for Nov 2026 (" + stamps + ")");

        W("=== M4. December: the new machine only; rental the next n/N, ONE month although November was billed; copies from its initial reading");
        DataTable dec = ForContract(ck, 2026, 12);
        W("  rows: " + Rows(dec));
        Expect(!Items(dec).Contains(oldK) && Items(dec).Contains(newK), "ForContract Dec: new only");
        Expect(!Items(InvoiceRun(ck, 2026, 12)).Contains(oldK) && Items(InvoiceRun(ck, 2026, 12)).Contains(newK), "Meter Invoice Run Dec: new only");
        Expect(!Fetch(ck, 2026, 12).Contains(oldK) && Fetch(ck, 2026, 12).Contains(newK), "PUMS fetch Dec: new serial only");
        DataRow rentRow = null, bkRow = null;
        foreach (DataRow r in dec.Rows)
        {
            if (L(r["ItemKey"]) != newK) continue;
            if (Convert.ToInt32(r["RentalToN"]) > 0) rentRow = r;
            if (Convert.ToString(r["Role"]) == "BK") bkRow = r;
        }
        Expect(rentRow != null && Convert.ToInt32(rentRow["RentalFromN"]) == 48 && Convert.ToInt32(rentRow["RentalToN"]) == 48 && Convert.ToInt32(rentRow["RentalMonthsDue"]) == 1 &&
               Convert.ToBoolean(rentRow["PrevHandled"]) && Convert.ToInt32(rentRow["LastRentalPeriod"]) == 0,
               "rental 48/60 (JAN 2027) once: due " + (rentRow == null ? "-" : rentRow["RentalMonthsDue"] + ", previous month billed " + rentRow["PrevHandled"] +
               ", the new meter never billed (" + rentRow["LastRentalPeriod"] + ") -- before the fix this was the two-month catch-up"));
        Expect(bkRow != null && Convert.ToDecimal(bkRow["LastReading"]) == 5m && D(bkRow["LastReadDate"]) == "15/11/2026",
               "BK previous reading = the new machine's initial reading 5 on 15/11/2026");
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = Build(ck, 2026, 12, dec, new DateTime(2026, 12, 27), 2700m, 30m);   // the FOC 2,000 carried over
        decimal total = 0m; int rentLines = 0;
        if (jobs != null)
            foreach (MeterInvoiceGenerator.InvoiceJob j in jobs.Values)
                foreach (MeterBillLine ln in j.Lines)
                {
                    bool bill = ln.Charge > 0m || ln.AlwaysBill || ln.NewMoneyRules;
                    if (!bill) continue;
                    total += ln.Charge;
                    if (ln.IsRental) rentLines++;
                    W("    Dec " + ln.ItemName + " " + ln.MeterTypeCode + " " + ln.MeterTypeName + " last " + ln.Last.ToString("0") + " cur " + ln.Current.ToString("0") + " copies " + ln.BillCopies.ToString("0") + " = " + ln.Charge.ToString("n2"));
                }
        Expect(rentLines == 1 && total == 150m + 21m + 13.5m, "December bills 150.00 rental + BK 2,700 - FOC 2,000 = 700 x 0.03 = 21.00 + CL 30 x 0.45 = 13.50 = " + total.ToString("n2"));

        W("=== M5. refusals around the pair");
        ReplaceRequest q2 = ScpMachineReplace.Load(_db, ck, newK);
        q2.ReplaceDate = new DateTime(2026, 11, 20); q2.NewSerial = "TESTRM0009";
        Expect(Has(ScpMachineReplace.Check(_db, q2).Errors, "only took over on 15/11/2026"), "replacing the new machine again in November: refused");
        // the conflict guard: a stamp arrives after the dialog loaded
        q2.ReplaceDate = new DateTime(2027, 1, 10);
        Exec("INSERT INTO dbo.zSCP2_MeterEntry (ItemMeterKey, PeriodYear, PeriodMonth, CurrentReading, Source, InvoicedDocNo) " +
             "SELECT TOP 1 ItemMeterKey, 2026, 12, 0, 'MANUAL', N'TEST-STAMP' FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + newK);
        string conflict = "";
        try { ScpMachineReplace.Apply(_db, q2); } catch (Exception ex) { conflict = ex.Message; }
        Expect(conflict.Contains("invoiced since this was opened"), "a stamp after the dialog opened: Apply refused (" + conflict + ")");
        Exec("DELETE FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocNo = N'TEST-STAMP'");
        Expect(Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ReplacesItemKey = " + newK)) == 0, "nothing written by the refused Apply");

        W("=== M6. delete the November invoice -> its stamps are released");
        ScpDeleteResult del = ScpInvoiceDelete.Delete(_db, ScpInvoiceDelete.ByDocNo(_db, new List<string> { novDoc }), false);
        W("  " + del.Summary.Replace("\r\n", " / "));
        ScpBillingRows.ReconcileDeletedInvoices(_db);
        int left = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.IV WHERE DocKey = " + dk));
        int st2 = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocKey = " + dk + " OR InvoicedDocNo = N'" + novDoc + "'"));
        int tr = Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk));
        Expect(left == 0 && st2 == 0 && tr == 0, "invoice left " + left + ", stamps left " + st2 + ", billed readings left " + tr);
        DataTable nov2 = ForContract(ck, 2026, 11);
        bool unbilled = Items(nov2).Contains(oldK);
        foreach (DataRow r in nov2.Rows) if (Convert.ToString(r["InvoicedDocNo"]).Length > 0) unbilled = false;
        Expect(unbilled, "November reloads as not billed, the old machine still due (its last month)");
    }

    /// <summary>The rows with in-memory readings (last + usage, read on the date), the open waives, Recalc, Build.</summary>
    private static Dictionary<string, MeterInvoiceGenerator.InvoiceJob> Build(long ck, int y, int m, DataTable rows, DateTime readOn, decimal bk, decimal cl)
    {
        Dictionary<string, List<decimal[]>> ladders = ScpMultiPrice.LoadLadders(_db);
        List<DataRow> visible = new List<DataRow>(), read = new List<DataRow>();
        foreach (DataRow r in rows.Rows)
        {
            bool flat = r["IsFlat"] != DBNull.Value && Convert.ToBoolean(r["IsFlat"]);
            string role = Convert.ToString(r["Role"]);
            if (!flat && (role == "BK" || role == "CL"))
            {
                r["CurrentReading"] = Convert.ToDecimal(r["LastReading"]) + (role == "BK" ? bk : cl);
                r["LastAuditDate"] = readOn;
                r["EntrySource"] = "MANUAL";
                read.Add(r);
            }
            r["Sel"] = true;
            visible.Add(r);
        }
        ScpBillingRows.ApplyOpenWaives(_db, rows, y, m);
        foreach (DataRow r in read) ScpBillingRows.Recalc(r, ladders, y, m);
        int already; Dictionary<long, string> snaps; string bt, bm;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(_db, rows, visible, ladders, y, m,
            ScpBillingRows.GroupingMode(_db), out already, out snaps, out bt, out bm);
        if (jobs == null) Expect(false, "Build refused: " + bt + " " + bm);
        _snaps = snaps;
        return jobs;
    }

    private static Dictionary<long, string> _snaps;

    private static string BillAndSave(long ck, int y, int m, DataTable rows, DateTime readOn, decimal bk, decimal cl)
    {
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = Build(ck, y, m, rows, readOn, bk, cl);
        if (jobs == null) return null;
        MeterInvoiceGenerator gen = new MeterInvoiceGenerator(_db, new DateTime(y, m, 27), readOn, y, m, _snaps);
        gen.Run(new List<MeterInvoiceGenerator.InvoiceJob>(jobs.Values), null, null);
        W("  saved " + string.Join(", ", gen.CreatedDocNos.ToArray()) + "; failed " + gen.Failed + " " + string.Join(" | ", gen.ErrorLog.ToArray()));
        Expect(gen.CreatedDocNos.Count == 1 && gen.Failed == 0, "one real invoice saved");
        return gen.CreatedDocNos.Count == 1 ? gen.CreatedDocNos[0] : null;
    }

    // ───────────────────────────── accrual (the month's own rental), a NEW CSSI typed in ─────────────────────────────

    private static void Accrual()
    {
        const string NO = "CSSI 00000005";
        long ck = Ck(NO), oldK = Ik(NO);
        W("=== Q1. a new CSSI (typed number) replaces " + NO + " (accrual, RA_60 100 from 1/9/2023) on 10/11/2026");
        ReplaceRequest q = ScpMachineReplace.Load(_db, ck, oldK);
        q.ReplaceDate = new DateTime(2026, 11, 10);
        q.NewServiceItemNo = "CSSI TESTRM-0003";
        q.NewSerial = "TESTRM0003";
        q.User = "TEST";
        foreach (ReplaceMeterLine x in q.Meters) if (x.IsRead) x.NewInitialReading = 1m;
        // a contract strategy rule scoped to this machine (as the book's 13 WAIVE-TARGET rules are): it must cover the new one too
        Exec("INSERT INTO dbo.zSCP2_ContractStrategyRule (ContractKey, ServiceItemKeys, Seq, RuleKind, Scope, TargetAmount) " +
             "VALUES (" + ck + ", N'" + oldK + "', 99, N'" + ScpStrategy.TYPE_WAIVE_TARGET + "', N'BKCL', 50)");
        q = ScpMachineReplace.Load(_db, ck, oldK);
        q.ReplaceDate = new DateTime(2026, 11, 10);
        q.NewServiceItemNo = "CSSI TESTRM-0003";
        q.NewSerial = "TESTRM0003";
        q.User = "TEST";
        foreach (ReplaceMeterLine x in q.Meters) if (x.IsRead) x.NewInitialReading = 1m;
        ReplaceCheckResult c = ScpMachineReplace.Check(_db, q);
        W("  " + c.Text().Replace("\r\n", "\r\n  "));
        Expect(c.Ok, "check passes");
        ReplaceResult res = ScpMachineReplace.Apply(_db, q);
        long newK = res.NewItemKey;
        Expect(res.NewServiceItemNo == "CSSI TESTRM-0003" && newK > 0, "created " + res.NewServiceItemNo + " (key " + newK + ")");
        string ruleKeys = Convert.ToString(_db.ExecuteScalar("SELECT ServiceItemKeys FROM dbo.zSCP2_ContractStrategyRule WHERE ContractKey = " + ck + " AND Seq = 99"));
        Expect(ruleKeys == oldK + "," + newK, "the machine-scoped WAIVE-TARGET rule now names both machines (" + ruleKeys + "); the plan said so: " +
               (c.Text().Contains("Strategy rules for") ? "yes" : "NO"));
        DataTable nov = ForContract(ck, 2026, 11), dec = ForContract(ck, 2026, 12);
        W("  Nov: " + Rows(nov));
        W("  Dec: " + Rows(dec));
        string nOld = "", nNew = "";
        foreach (DataRow r in nov.Rows) if (L(r["ItemKey"]) == oldK && Convert.ToString(r["Role"]) == "RENTAL") nOld = Convert.ToString(r["MeterTypeName"]) + " " + Convert.ToDecimal(r["TotalCharges"]).ToString("n2");
        foreach (DataRow r in dec.Rows) if (L(r["ItemKey"]) == newK && Convert.ToString(r["Role"]) == "RENTAL") nNew = Convert.ToString(r["MeterTypeName"]) + " " + Convert.ToDecimal(r["TotalCharges"]).ToString("n2");
        Expect(Items(nov).Contains(oldK) && !Items(nov).Contains(newK) && nOld.Contains("(39/60)") && nOld.EndsWith("100.00"),
               "November: the old machine only, its rental " + nOld);
        Expect(Items(dec).Contains(newK) && !Items(dec).Contains(oldK) && nNew.Contains("(40/60)") && nNew.EndsWith("100.00"),
               "December: the new machine only, its rental " + nNew + " (the count carries on)");
    }

    // ───────────────────────────── Rental Consolidation carry-over (throw-away) ─────────────────────────────

    private static void Consol()
    {
        long oldK = Ik("CSSI 00003205");
        long ck = L(_db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Item WHERE ItemKey = " + oldK));
        DataTable mem = Q("SELECT ci.ConsolKey, ci.Pos, ISNULL(ci.LineText,'') AS LineText, rc.ConsolName FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey WHERE ci.ItemKey = " + oldK);
        Expect(mem.Rows.Count == 1, "CSSI 00003205 is a member of " + (mem.Rows.Count > 0 ? mem.Rows[0]["ConsolName"] + " (Pos " + mem.Rows[0]["Pos"] + ", line text '" + mem.Rows[0]["LineText"] + "')" : "nothing"));
        if (mem.Rows.Count == 0) return;
        long consol = L(mem.Rows[0]["ConsolKey"]);
        W("  October before: " + ConsolLine(consol, 2026, 10, oldK, 0));

        W("=== R1. a new test machine replaces CSSI 00003205 on 15/10/2026");
        ReplaceRequest q = ScpMachineReplace.Load(_db, ck, oldK);
        q.ReplaceDate = new DateTime(2026, 10, 15);
        q.NewServiceItemNo = "CSSI TESTRM-0002";
        q.NewSerial = "TESTRM0002";
        q.NewItemCode = "";
        q.User = "TEST";
        foreach (ReplaceMeterLine x in q.Meters) if (x.IsRead) x.NewInitialReading = 10m;
        ReplaceCheckResult c = ScpMachineReplace.Check(_db, q);
        W("  " + c.Text().Replace("\r\n", "\r\n  "));
        Expect(c.Ok, "check passes");
        ReplaceResult res = ScpMachineReplace.Apply(_db, q);
        long newK = res.NewItemKey;
        DataTable after = Q("SELECT ci.ItemKey, ci.Pos, ISNULL(ci.LineText,'') AS LineText FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey = " + consol + " AND ci.ItemKey IN (" + oldK + "," + newK + ")");
        Expect(after.Rows.Count == 1 && L(after.Rows[0]["ItemKey"]) == newK && Convert.ToString(after.Rows[0]["Pos"]) == Convert.ToString(mem.Rows[0]["Pos"]) &&
               Convert.ToString(after.Rows[0]["LineText"]) == Convert.ToString(mem.Rows[0]["LineText"]),
               "the member is now " + res.NewServiceItemNo + " with the same Pos / line text; the old machine is not a member");
        W("=== R2. the machine's contract (CSSI 3635) bills on day " + q.OldBillingDay + ": 15/10 is after it, so the old machine's last period is NOV 2026, the new one's first DEC 2026");
        string oct = ConsolLine(consol, 2026, 10, oldK, newK);
        W("  Oct: " + oct);
        Expect(oct.StartsWith("34 machines") && oct.Contains("old yes") && oct.Contains("new no") && oct.Contains("own invoices: no rental"), "October consolidated: 34 machines, the old one in");
        string nov = ConsolLine(consol, 2026, 11, oldK, newK);
        W("  Nov: " + nov);
        Expect(nov.StartsWith("34 machines") && nov.Contains("old yes") && nov.Contains("new no") && nov.Contains("own invoices: no rental") && nov.Contains("in its place"),
               "November (its last period) consolidated: 34 machines, the old one in, in the member's position, nothing on the school's own invoice");
        W("=== R3. December: the new machine's rental on the consolidated invoice, the old one gone");
        string dec = ConsolLine(consol, 2026, 12, oldK, newK);
        W("  Dec: " + dec);
        Expect(dec.StartsWith("34 machines") && dec.Contains("old no") && dec.Contains("new yes") && dec.Contains("own invoices: no rental"), "December consolidated: 34 machines, the new one in");
    }

    /// <summary>The consolidated rental of one month, the way the Meter Invoice Run bills a day: every member contract's rows in one Build.</summary>
    private static string ConsolLine(long consol, int y, int m, long oldK, long newK)
    {
        List<long> cks = new List<long>();
        foreach (DataRow r in Q("SELECT DISTINCT i.ContractKey FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey WHERE ci.ConsolKey = " + consol +
                                " UNION SELECT ContractKey FROM dbo.zSCP2_Item WHERE ItemKey IN (" + oldK + "," + newK + ") AND ContractKey IS NOT NULL").Rows)
            cks.Add(L(r["ContractKey"]));
        DataTable rows = null;
        foreach (long ck in cks)
        {
            DataTable t = ForContract(ck, y, m);
            if (rows == null) rows = t; else foreach (DataRow r in t.Rows) rows.ImportRow(r);
        }
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = Build(0, y, m, rows, new DateTime(y, m, 20), 0m, 0m);
        if (jobs == null) return "refused";
        int machines = 0; decimal amt = 0m; bool hasOld = false, hasNew = false, ownRent = false; int oldPos = -1;
        foreach (MeterInvoiceGenerator.InvoiceJob j in jobs.Values)
            foreach (MeterBillLine ln in j.Lines)
            {
                if (!ln.IsRental) continue;
                if (j.ConsolKey == consol)
                {
                    machines++; amt += ln.Charge;
                    if (ln.ItemKey == oldK) { hasOld = true; oldPos = j.Lines.IndexOf(ln); }
                    if (ln.ItemKey == newK) hasNew = true;
                }
                else if (ln.ItemKey == oldK || ln.ItemKey == newK) ownRent = true;
            }
        // the member's Pos among the consolidation's members (the line order the invoice prints)
        int expected = -1;
        if (hasOld)
        {
            // where the member's position puts it: the members (with a rental line) before it
            object rank = _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey = " + consol + " AND ci.Pos < " +
                                            "(SELECT TOP 1 Pos FROM dbo.zSCP2_RentalConsolItem WHERE ConsolKey = " + consol + " AND ItemKey IN (" + oldK + "," + (newK > 0 ? newK : oldK) + "))");
            expected = Convert.ToInt32(rank);
        }
        return machines + " machines " + amt.ToString("n2") + ", old " + (hasOld ? "yes" : "no") +
               (hasOld ? " (printed " + (oldPos + 1) + " of " + machines + (oldPos == expected ? ", in its place" : ", expected " + (expected + 1)) + ")" : "") +
               ", new " + (newK > 0 ? (hasNew ? "yes" : "no") : "-") + ", own invoices: " + (ownRent ? "RENTAL (wrong)" : "no rental");
    }

    // ───────────────────────────── the screens, offscreen ─────────────────────────────

    private static object F(object o, string name)
    {
        FieldInfo f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
        return f == null ? null : f.GetValue(o);
    }

    private static void Snap(Control c, string name)
    {
        using (Bitmap bmp = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height)))
        {
            c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
            string png = Path.Combine(OUT, name + ".png");
            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            W("  picture " + png);
        }
    }

    private static void FormTest()
    {
        foreach (string no in new string[] { "CSSI 00003208", "CSSI 00000038" })
        {
            long ck = Ck(no);
            using (Form cf = new ServiceContractPhotocopier.ServiceContract.OperationForms.zSCP2_Contract_Form(_db, ck))
            {
                cf.StartPosition = FormStartPosition.Manual; cf.Location = new Point(-6000, -6000); cf.ShowInTaskbar = false;
                cf.Size = new Size(1700, 900);
                cf.Show(); Application.DoEvents();
                DevExpress.XtraEditors.SimpleButton b = (DevExpress.XtraEditors.SimpleButton)F(cf, "BtnItemReplace");
                DevExpress.XtraGrid.Views.Grid.GridView v = (DevExpress.XtraGrid.Views.Grid.GridView)F(cf, "GridViewItems");
                DevExpress.XtraGrid.GridControl g = (DevExpress.XtraGrid.GridControl)F(cf, "GridItems");
                W("=== " + no + " contract screen: button '" + (b == null ? "missing" : b.Text) + "' visible " + (b != null && b.Visible) + ", enabled " + (b != null && b.Enabled));
                MethodInfo style = cf.GetType().GetMethod("GridViewItems_ReplaceRowStyle", BindingFlags.NonPublic | BindingFlags.Instance);
                int pairs = 0;
                for (int i = 0; i < v.RowCount; i++)
                {
                    object kind = v.GetRowCellValue(i, "ReplaceKind");
                    DevExpress.Utils.AppearanceObject ap = new DevExpress.Utils.AppearanceObject();
                    DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs ea = new DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs(i, DevExpress.XtraGrid.Views.Base.GridRowCellState.Default, ap);
                    style.Invoke(cf, new object[] { v, ea });
                    string col = ap.Options.UseBackColor ? ap.BackColor.R + "," + ap.BackColor.G + "," + ap.BackColor.B : "default";
                    W("  row " + i + ": " + v.GetRowCellValue(i, "ServiceItemNo") + " " + v.GetRowCellValue(i, "SerialNumber") + " inactive " + v.GetRowCellValue(i, "Inactive") +
                      " | '" + v.GetRowCellValue(i, "ReplaceInfo") + "' | kind " + kind + " | colour " + col);
                    if (kind != null && kind != DBNull.Value && Convert.ToInt32(kind) > 0) pairs++;
                }
                Expect(b != null && b.Enabled && pairs == 2, no + ": Replace Machine... enabled, the pair shown (" + pairs + " rows marked)");
                if (no == "CSSI 00003208")
                {
                    Expect(Convert.ToString(v.GetRowCellValue(0, "ReplaceInfo")) == "Replaced by CSSI 00003208 on 19/06/2026" &&
                           Convert.ToString(v.GetRowCellValue(1, "ReplaceInfo")) == "Replaces CSSI 00001292 (19/06/2026)", "the texts, old row first");
                }
                v.FocusedRowHandle = 0;
                MethodInfo ed = cf.GetType().GetMethod("GridViewItems_ShowingEditor", BindingFlags.NonPublic | BindingFlags.Instance);
                v.FocusedColumn = v.Columns.ColumnByFieldName("BranchCode");
                System.ComponentModel.CancelEventArgs ce = new System.ComponentModel.CancelEventArgs();
                ed.Invoke(cf, new object[] { v, ce });
                Expect(ce.Cancel, "the replaced machine's row cannot be edited in the grid");
                Snap(g, "replace_grid_" + no.Replace(" ", "_"));
                ((ServiceContractPhotocopier.ServiceContract.OperationForms.zSCP2_Contract_Form)cf).GetType().GetField("_dirty", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(cf, false);
                cf.Close();
            }
        }
        // the dialog on the new machine of the migrated pair (a later replacement, only checked)
        long ck2 = Ck("CSSI 00003208"), item = Ik("CSSI 00003208");
        using (Form f = new ServiceContractPhotocopier.ServiceContract.OperationForms.ReplaceMachine_Form(_db, ck2, item))
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-6000, -6000); f.ShowInTaskbar = false;
            f.Show(); Application.DoEvents();
            ((DevExpress.XtraEditors.DateEdit)F(f, "DtReplace")).EditValue = new DateTime(2026, 12, 10);
            ((DevExpress.XtraEditors.TextEdit)F(f, "TxtSerial")).Text = "XYZ99001";
            DevExpress.XtraGrid.Views.Grid.GridView mv = (DevExpress.XtraGrid.Views.Grid.GridView)F(f, "GridViewMeters");
            for (int i = 0; i < mv.RowCount; i++)
                if (Convert.ToBoolean(mv.GetRowCellValue(i, "IsRead"))) mv.SetRowCellValue(i, "NewReading", 12m);
            f.GetType().GetMethod("BtnCheck_Click", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(f, new object[] { null, EventArgs.Empty });
            Application.DoEvents();
            string memo = ((DevExpress.XtraEditors.MemoEdit)F(f, "MemoPreview")).Text;
            W("=== the dialog '" + f.Text + "': meters " + mv.RowCount + ", Replace enabled " + ((DevExpress.XtraEditors.SimpleButton)F(f, "BtnReplace")).Enabled);
            W("  " + ((DevExpress.XtraEditors.LabelControl)F(f, "LblOld")).Text);
            W("  " + memo.Replace("\r\n", "\r\n  "));
            Expect(mv.RowCount == 3 && memo.Contains("DEC 2026") && memo.Contains("From JAN 2027") && !memo.Contains("NOT POSSIBLE"), "the dialog loads, lists 3 meters and checks the plan");
            Snap(f, "replace_dialog_CSSI_00003208");
            f.GetType().GetField("_savedOk", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(f, true);
            f.Close();
        }
        Expect(Convert.ToInt32(_db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ReplacesItemKey = " + item)) == 0, "nothing saved by the dialog check");
    }
}
