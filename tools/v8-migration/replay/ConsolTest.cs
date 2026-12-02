using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes;

/// <summary>
/// Rental Consolidation, end to end on the copy AED_ATPNEW_REPLAYRC ONLY (refuses any other book):
/// the Meter Invoice Run's own load (ScpInvoiceRun.LoadRows / BuildItems) for 20/10/2026, the gap question,
/// Build, a REAL saved invoice (MeterInvoiceGenerator), its stamps / snapshot / Billing History, deleting it
/// (ScpInvoiceDelete -> ReconcileDeletedInvoices), and a member machine inactive / its contract expired.
/// Every change it makes to master data is put back at the end.
/// consoltest.exe [all|gen|members]
/// </summary>
internal static class ConsolTest
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("REPLAY_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\RC2";
    private const string BOOK = "AED_ATPNEW_REPLAYRC";
    private const int Y = 2026, M = 10, DAY = 20;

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
        try { return Run(args.Length > 0 ? args[0] : "all"); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    private static DBSetting _db;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string what)
    {
        _db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", BOOK, false);
        string actual = Convert.ToString(_db.ExecuteScalar("SELECT DB_NAME()"));
        if (!actual.Equals(BOOK, StringComparison.OrdinalIgnoreCase)) throw new Exception("connected to " + actual);
        new AutoCount.Authentication.UserSession(_db);
        if (!AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN")) throw new Exception("login failed");
        Console.WriteLine("book " + actual + ", plug-in " + typeof(ScpRentalConsol).Assembly.Location);
        string grp = ScpInvoiceRun.GroupingMode(_db);

        if (what == "all" || what == "gen") TestGenerateDelete(grp);
        if (what == "all" || what == "members") TestMembers(grp);
        if (what == "all" || what == "rules") TestRules(grp);
        return 0;
    }

    private static void W(string s) { Console.WriteLine(s); }

    private static void Exec(string sql)
    {
        // only ever this copy
        _db.ExecuteNonQuery("IF DB_NAME() <> N'" + BOOK + "' THROW 50000, 'wrong book', 1; " + sql);
    }

    private static DataTable Q(string sql) { return _db.GetDataTable(sql, false); }

    private static List<InvoiceRunItem> Items(string grp, out DataTable rows, out Dictionary<string, List<decimal[]>> ladders)
    {
        rows = ScpInvoiceRun.LoadRows(_db, Y, M, DAY, false, "", out ladders);
        return ScpInvoiceRun.BuildItems(rows, grp, Y, M);
    }

    private static InvoiceRunItem Find(List<InvoiceRunItem> items, string code)
    {
        foreach (InvoiceRunItem it in items) if (it.ConsolKey > 0 && it.ContractNo == code) return it;
        return null;
    }

    private static void Show(InvoiceRunItem it)
    {
        if (it == null) { W("  (no consolidated invoice on the list)"); return; }
        W("  item " + it.JobKey + " | " + it.ContractNo + " | " + it.Customer + " | " + it.Kind + " | " + it.Detail +
          " | machines " + it.Machines.Count + " | contracts " + it.Contracts.Count + " | " + it.StatusText +
          " | amount " + it.Amount.ToString("n2") + " | date " + ScpInvoiceRun.DefaultDocDate(it).ToString("dd/MM/yyyy"));
    }

    private static Dictionary<string, MeterInvoiceGenerator.InvoiceJob> BuildFor(DataTable rows, List<DataRow> all,
        Dictionary<string, List<decimal[]>> ladders, string grp, HashSet<string> keys, out Dictionary<long, string> snaps)
    {
        foreach (DataRow r in rows.Rows)
            r["Sel"] = keys.Contains(Convert.ToString(r[ScpInvoiceRun.COL_JOBKEY])) && !ScpInvoiceRun.IsInvoiced(r);
        int already; string bt, bm;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(_db, rows, all, ladders, Y, M, grp,
            out already, out snaps, out bt, out bm);
        if (jobs == null) W("  REFUSED " + bt + ": " + bm);
        return jobs;
    }

    private static void ShowJobs(Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs)
    {
        if (jobs == null) return;
        foreach (KeyValuePair<string, MeterInvoiceGenerator.InvoiceJob> kv in jobs)
        {
            MeterInvoiceGenerator.InvoiceJob j = kv.Value;
            List<ScpFoldedLine> rows = ScpInvoiceLayout.Fold(_db, j.Lines);
            decimal tot = 0m;
            foreach (ScpFoldedLine r in rows) tot += r.PrintTotal;
            W("  job " + kv.Key + " | " + j.DebtorCode + " | ref " + j.RefDocNo + " | " + j.Description + " | " +
              (j.DocDate.HasValue ? j.DocDate.Value.ToString("dd/MM/yyyy") : "-") + " | " + j.Lines.Count + " lines -> " +
              rows.Count + " printed rows | " + tot.ToString("n2") + " | " + j.Label);
        }
    }

    private static void TestGenerateDelete(string grp)
    {
        W("=== A. the Meter Invoice Run's list for " + DAY + "/" + M + "/" + Y);
        DataTable rows; Dictionary<string, List<decimal[]>> ladders;
        List<InvoiceRunItem> items = Items(grp, out rows, out ladders);
        int rc = 0;
        foreach (InvoiceRunItem it in items) if (it.ConsolKey > 0) { rc++; Show(it); }
        W("  " + items.Count + " invoices on the day's list, " + rc + " consolidated");
        InvoiceRunItem pm = Find(items, "CSSI 00002136");
        if (pm == null) throw new Exception("PPD MERSING not on the list");
        int consolRows = 0, named = 0;
        foreach (DataRow r in rows.Rows)
            if (ScpRentalConsol.KeyOfRow(r) == pm.ConsolKey) { consolRows++; if (Convert.ToString(r[ScpRentalConsol.COL_NAME]) == "PPD MERSING") named++; }
        W("  rows on the consolidated invoice: " + consolRows + ", with the Consolidation column = PPD MERSING: " + named);

        W("=== B. generate only part of it: the gap question");
        List<DataRow> all = new List<DataRow>();
        foreach (DataRow r in rows.Rows) all.Add(r);
        foreach (DataRow r in rows.Rows) r["Sel"] = false;
        int ticked = 0;
        foreach (DataRow r in pm.Rows) { if (ticked < 23) { r["Sel"] = true; ticked++; } }
        List<ScpRentalConsol.Gap> gaps = ScpRentalConsol.FindGaps(_db, rows, Y, M);
        W("  ticked " + ticked + " of " + pm.Rows.Count + " rows -> gaps: " + gaps.Count + (gaps.Count > 0 ? ", machines left out " + gaps[0].Machines : ""));
        if (gaps.Count > 0) W("  question: " + ScpRentalConsol.GapQuestion(gaps).Replace("\r\n", " / "));
        int notOnList = ScpRentalConsol.TickGaps(gaps);
        W("  after Yes: not on the list " + notOnList + ", gaps now " + ScpRentalConsol.FindGaps(_db, rows, Y, M).Count);

        W("=== C. Build + save the consolidated invoice (MeterInvoiceGenerator, as Generate does)");
        HashSet<string> keys = new HashSet<string>(); keys.Add(pm.JobKey);
        Dictionary<long, string> snaps;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = BuildFor(rows, all, ladders, grp, keys, out snaps);
        ShowJobs(jobs);
        MeterInvoiceGenerator gen = new MeterInvoiceGenerator(_db, DateTime.Today, DateTime.Now, Y, M, snaps);
        gen.Run(new List<MeterInvoiceGenerator.InvoiceJob>(jobs.Values), null, null);
        W("  created " + string.Join(", ", gen.CreatedDocNos.ToArray()) + "; failed " + gen.Failed + " " + string.Join(" | ", gen.ErrorLog.ToArray()));
        if (gen.CreatedDocNos.Count != 1) throw new Exception("expected one invoice");
        string docNo = gen.CreatedDocNos[0];

        W("=== D. the saved invoice");
        DataTable iv = Q("SELECT DocKey, DocNo, CONVERT(varchar(10), DocDate, 103) AS DocDate, DebtorCode, Ref, RefDocNo, Description, Remark1, NetTotal, Tax FROM dbo.IV WHERE DocNo = N'" + docNo + "'");
        DataRow h = iv.Rows[0];
        long dk = Convert.ToInt64(h["DocKey"]);
        W("  " + h["DocNo"] + " | " + h["DocDate"] + " | " + h["DebtorCode"] + " | Ref " + h["Ref"] + " | RefDocNo " + h["RefDocNo"] + " | " + h["Description"] +
          " | Remark1 " + h["Remark1"] + " | NetTotal " + Convert.ToDecimal(h["NetTotal"]).ToString("n2") + " | Tax " + Convert.ToDecimal(h["Tax"]).ToString("n2"));
        foreach (DataRow r in Q("SELECT COUNT(*) AS n, SUM(SubTotal) AS s, MIN(ItemCode) AS i1, MAX(ItemCode) AS i2, MIN(TaxCode) AS t1, MAX(TaxCode) AS t2, " +
                                "MIN(AccNo) AS a1, MAX(AccNo) AS a2, MIN(UnitPrice) AS p1, MAX(UnitPrice) AS p2 FROM dbo.IVDTL WHERE DocKey = " + dk + " AND ISNULL(ItemCode,'') <> ''").Rows)
            W("  charge lines " + r["n"] + " = " + Convert.ToDecimal(r["s"]).ToString("n2") + " | item " + r["i1"] + ".." + r["i2"] + " | tax " + r["t1"] + ".." + r["t2"] +
              " | account " + r["a1"] + ".." + r["a2"] + " | unit price " + r["p1"] + ".." + r["p2"]);
        int shown = 0;
        foreach (DataRow r in Q("SELECT Seq, ISNULL(ItemCode,'') AS ItemCode, Description, Qty, UnitPrice, SubTotal, ISNULL(TaxCode,'') AS TaxCode FROM dbo.IVDTL WHERE DocKey = " + dk + " ORDER BY Seq").Rows)
            if (shown++ < 8) W("    " + r["Seq"] + " | " + r["ItemCode"] + " | " + r["Description"] + " | " + r["Qty"] + " x " + r["UnitPrice"] + " = " + r["SubTotal"] + " | " + r["TaxCode"]);
        W("  meter stamps on it: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocKey = " + dk) +
          " (meters " + _db.ExecuteScalar("SELECT COUNT(DISTINCT e.ItemMeterKey) FROM dbo.zSCP2_MeterEntry e WHERE e.InvoicedDocKey = " + dk) + ")" +
          ", meter trans " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk) +
          ", reading log " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterReadingLog WHERE DocNo = N'" + docNo + "'"));
        W("  contract snapshots: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ContractSnapshot WHERE InvoiceDocKey = " + dk) +
          " rows for " + _db.ExecuteScalar("SELECT COUNT(DISTINCT ContractKey) FROM dbo.zSCP2_ContractSnapshot WHERE InvoiceDocKey = " + dk) + " contracts");
        long memberCk = Convert.ToInt64(_db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 00002104'"));
        foreach (DataRow r in ScpBillingHistory.Load(_db, "i.ContractKey", memberCk).Rows)
            W("  Billing History of CSSI 00002104: " + r["Invoice No"] + " | billed to " + r["Billed To"] + " | consolidation '" + r["Consolidation"] + "' | " +
              Convert.ToDecimal(r["Amount"]).ToString("n2") + " | meters " + r["Meters"]);
        long c3639 = Convert.ToInt64(_db.ExecuteScalar("SELECT ContractKey FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 3639'"));
        foreach (DataRow r in ScpBillingHistory.Load(_db, "i.ContractKey", c3639).Rows)
            W("  Billing History of CSSI 3639: " + r["Invoice No"] + " | billed to " + r["Billed To"] + " | consolidation '" + r["Consolidation"] + "' | meters " + r["Meters"]);
        // what Bulk Email Invoice reads: the invoice's own customer and that customer's e-mail
        foreach (DataRow r in Q("SELECT IV.DebtorCode, ISNULL(D.EmailAddress,'') AS EmailAddress FROM dbo.IV IV LEFT JOIN dbo.Debtor D ON D.AccNo = IV.DebtorCode WHERE IV.DocKey = " + dk).Rows)
            W("  e-mail goes to the invoice's customer " + r["DebtorCode"] + " <" + r["EmailAddress"] + ">");

        W("=== E. the list after Generate");
        items = Items(grp, out rows, out ladders);
        Show(Find(items, "CSSI 00002136"));

        W("=== F. delete the consolidated invoice (ScpInvoiceDelete, as the run's Delete button)");
        ScpDeleteResult res = ScpInvoiceDelete.Delete(_db, ScpInvoiceDelete.ByDocNo(_db, new List<string> { docNo }), false);
        W("  " + res.Summary.Replace("\r\n", " / "));
        ScpBillingRows.ReconcileDeletedInvoices(_db);
        W("  invoice left: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.IV WHERE DocKey = " + dk) +
          ", stamps left: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry WHERE InvoicedDocKey = " + dk) +
          ", meter trans left: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans WHERE SalesInvoiceDocKey = " + dk) +
          ", rental meters of PPD MERSING still stamped for Oct: " + _db.ExecuteScalar(
              "SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
              "JOIN dbo.zSCP2_RentalConsolItem ci ON ci.ItemKey = m.ItemKey JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey " +
              "WHERE rc.ConsolCode = N'CSSI 00002136' AND e.PeriodYear = 2026 AND e.PeriodMonth = 10 AND ISNULL(e.InvoicedDocNo,'') <> ''"));
        items = Items(grp, out rows, out ladders);
        InvoiceRunItem back = Find(items, "CSSI 00002136");
        Show(back);
        int ready = 0;
        if (back != null) foreach (DataRow r in back.Rows) if (!ScpInvoiceRun.IsInvoiced(r)) ready++;
        W("  rows ready again: " + ready + " of " + (back == null ? 0 : back.Rows.Count));
    }

    private static void TestMembers(string grp)
    {
        // what gets changed, to put back
        DataTable item = Q("SELECT ItemKey, Inactive, ServiceExpiryDate FROM dbo.zSCP2_Item WHERE ServiceItemNo IN (N'CSSI 00002128', N'CSSI 00002126')");
        DataTable con = Q("SELECT ContractKey, Inactive, InactiveDate, InactiveReason, ServiceExpiryDate FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 00002127'");
        try
        {
            W("=== G. one member machine inactive (CSSI 00002128)");
            Exec("UPDATE dbo.zSCP2_Item SET Inactive = 'Y' WHERE ServiceItemNo = N'CSSI 00002128'");
            OneRun(grp);
            Exec("UPDATE dbo.zSCP2_Item SET Inactive = 'N' WHERE ServiceItemNo = N'CSSI 00002128'");

            W("=== H. one member contract expired 30/09/2026 and auto-retired as the plug-in does on load (CSSI 00002127)");
            Exec("UPDATE dbo.zSCP2_Contract SET ServiceExpiryDate = '2026-09-30' WHERE ContractNo = N'CSSI 00002127'; " +
                 "UPDATE dbo.zSCP2_Contract SET Inactive='Y', InactiveDate=ServiceExpiryDate, InactiveReason='Expired (auto)' " +
                 "WHERE ContractNo = N'CSSI 00002127' AND Inactive='N' AND ServiceExpiryDate < DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1)");
            OneRun(grp);
            RestoreContract(con);

            W("=== I. one member machine's own expiry 30/09/2026, contract still running (CSSI 00002126) -- the book's 'include expired items' setting decides");
            W("  INCLUDE_EXPIRED_ITEMS = " + ServiceContractPhotocopier.Data.PumsConfig.GetBool(_db,
                ServiceContractPhotocopier.Data.PumsConfig.KEY_INCLUDE_EXPIRED_ITEMS, ServiceContractPhotocopier.Data.PumsConfig.DEFAULT_INCLUDE_EXPIRED_ITEMS));
            Exec("UPDATE dbo.zSCP2_Item SET ServiceExpiryDate = '2026-09-30' WHERE ServiceItemNo = N'CSSI 00002126'");
            OneRun(grp);
        }
        finally
        {
            foreach (DataRow r in item.Rows)
                Exec("UPDATE dbo.zSCP2_Item SET Inactive = N'" + r["Inactive"] + "', ServiceExpiryDate = " +
                     (r["ServiceExpiryDate"] == DBNull.Value ? "NULL" : "'" + Convert.ToDateTime(r["ServiceExpiryDate"]).ToString("yyyy-MM-dd") + "'") +
                     " WHERE ItemKey = " + r["ItemKey"]);
            RestoreContract(con);
            W("  master data put back: " + Q("SELECT STRING_AGG(ServiceItemNo + ' ' + Inactive + ' ' + ISNULL(CONVERT(varchar(10), ServiceExpiryDate, 120),'-'), ', ') AS x FROM dbo.zSCP2_Item WHERE ServiceItemNo IN (N'CSSI 00002128', N'CSSI 00002126')").Rows[0]["x"] +
              " / " + Q("SELECT ContractNo + ' ' + Inactive + ' ' + CONVERT(varchar(10), ServiceExpiryDate, 120) AS x FROM dbo.zSCP2_Contract WHERE ContractNo = N'CSSI 00002127'").Rows[0]["x"]);
        }
        W("=== J. back to normal");
        OneRun(grp);
    }

    /// <summary>The checks: Save's validation, and Build refusing a rental that depends on copies not in the run.</summary>
    private static void TestRules(string grp)
    {
        W("=== K. validation (ScpRentalConsol.Validate) on a test consolidation -- nothing is saved");
        RentalConsol t = new RentalConsol();
        t.Code = "CSSI 00002136"; t.Name = ""; t.DebtorCode = "3000-ZZZZZ"; t.LineMode = 'T';
        foreach (string no in new string[] { "CSSI 00002051", "CSSI 00000001", "CSSI 00002104", "CSSI 00002104" })
        {
            RentalConsolMember m = new RentalConsolMember();
            m.ItemKey = Convert.ToInt64(_db.ExecuteScalar("SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = N'" + no + "'"));
            m.ServiceItemNo = no;
            t.Members.Add(m);
        }
        foreach (string e in ScpRentalConsol.Validate(_db, t)) W("  - " + e);

        W("=== L. a member machine gets a waive by target (test meter, removed after): Build must refuse the rental-only run");
        long item = Convert.ToInt64(_db.ExecuteScalar("SELECT ItemKey FROM dbo.zSCP2_Item WHERE ServiceItemNo = N'CSSI 00002104'"));
        try
        {
            Exec("INSERT dbo.zSCP2_ItemMeter (ItemKey, MeterTypeCode, MeterRole, ChargesRate, Description, WaiveTargetAmount) " +
                 "VALUES (" + item + ", N'WAIVE', 'WAIVE', 0, N'CONSOLTEST waive', 100)");
            RentalConsol pm = ScpRentalConsol.Load(_db, Convert.ToInt64(_db.ExecuteScalar("SELECT ConsolKey FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = N'CSSI 00002136'")));
            foreach (string e in ScpRentalConsol.Validate(_db, pm)) W("  validate: " + e);
            OneRun(grp);
        }
        finally
        {
            Exec("DELETE FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + item + " AND MeterTypeCode = N'WAIVE' AND Description = N'CONSOLTEST waive'");
            W("  test waive meter removed: " + _db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + item + " AND MeterTypeCode = N'WAIVE'"));
        }
    }

    private static void RestoreContract(DataTable con)
    {
        foreach (DataRow r in con.Rows)
            Exec("UPDATE dbo.zSCP2_Contract SET Inactive = N'" + r["Inactive"] + "', InactiveDate = " +
                 (r["InactiveDate"] == DBNull.Value ? "NULL" : "'" + Convert.ToDateTime(r["InactiveDate"]).ToString("yyyy-MM-dd") + "'") +
                 ", InactiveReason = " + (r["InactiveReason"] == DBNull.Value ? "NULL" : "N'" + Convert.ToString(r["InactiveReason"]).Replace("'", "''") + "'") +
                 ", ServiceExpiryDate = '" + Convert.ToDateTime(r["ServiceExpiryDate"]).ToString("yyyy-MM-dd") + "' WHERE ContractKey = " + r["ContractKey"]);
    }

    /// <summary>The day's list, all of PPD MERSING ticked, the gap check, Build: what the invoice would be.</summary>
    private static void OneRun(string grp)
    {
        DataTable rows; Dictionary<string, List<decimal[]>> ladders;
        List<InvoiceRunItem> items = Items(grp, out rows, out ladders);
        InvoiceRunItem pm = Find(items, "CSSI 00002136");
        Show(pm);
        if (pm == null) return;
        List<DataRow> all = new List<DataRow>();
        foreach (DataRow r in rows.Rows) all.Add(r);
        foreach (DataRow r in rows.Rows) r["Sel"] = Convert.ToString(r[ScpInvoiceRun.COL_JOBKEY]) == pm.JobKey;
        W("  gaps with the whole item ticked: " + ScpRentalConsol.FindGaps(_db, rows, Y, M).Count);
        HashSet<string> keys = new HashSet<string>(); keys.Add(pm.JobKey);
        Dictionary<long, string> snaps;
        ShowJobs(BuildFor(rows, all, ladders, grp, keys, out snaps));
    }
}
