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
/// Phase 4 of the V8 migration: bill October 2026 again, with the plug-in, for every migrated
/// contract, and keep what it would have printed so it can be held against MR2610.
///
/// <para>Runs against a COPY of the book (AED_ATPNEW_REPLAY*), never AED_ATPNEW itself. Readings are
/// set in memory: previous = the V8 September billed reading, current = the October one (ATP_MIG
/// stg_replay). Rows go through the plug-in's own path: ScpBillingRows.ForContract, Recalc,
/// ScpInvoiceJobs.Build, then the billable filter MeterInvoiceGenerator.Run applies.</para>
///
/// <para>1.5.0.17: the meter type's "divide usage by N" comes with ForContract's rows. Waive entries
/// (zSCP2_MeterWaive) are put on the rows by PrefillFromStaging, due by the period end; once the
/// in-memory reading is set they are put on again due by that reading's date (LastAuditDate) with
/// ScpBillingRows.ApplyOpenWaives -- what the Meter Reading screen does (RefreshWaives) -- and only
/// then is the row recalculated. The plug-in folder can be set with REPLAY_PLUGIN_DIR (default
/// bin\Debug).</para>
///
/// <para>Two ways to get the printed lines:
/// <list type="bullet">
/// <item><b>doc</b> -- ScpInvoiceBuilder.BuildInvoice: the real AutoCount document (never saved), so
/// amount, account and tax code are AutoCount's own. About 5-15 s per invoice on this PC
/// (AutoCount spends ~150 ms on every detail row), so run it in slices.</item>
/// <item><b>fast</b> -- the same folded lines, with each line's money set the way BuildInvoice sets
/// it (Qty x Unit Price rounded, merged / tier rows stated), the tax code from ScpLineTax and the
/// account from the item group. Seconds for the whole book; checked against doc.</item>
/// </list></para>
///
/// <para>Rental Consolidation (27/11): the contracts whose machines share a consolidation are billed TOGETHER, in one
/// ScpInvoiceJobs.Build, as the Meter Invoice Run bills a day -- that is the only way their rentals can meet on one
/// invoice. Every other contract is billed alone, exactly as before. The consolidated invoice is kept under the
/// pseudo contract key -ConsolKey with ContractNo = the consolidation's code (CSSI 00002136, the fake Master
/// Accounting CSSI the rentals were typed on), and {prefix}inv.Consol carries the code.</para>
///
/// Usage: replay.exe book fast|doc|init all|top:N|slice:i/n|list:No1,No2,...|&lt;ContractNo&gt;
///   init drops and re-creates the output tables of both modes (rp_* = doc, rpf_* = fast).
///   REPLAY_TAG=rc writes rprc_* (fast) / rprcd_* (doc) instead, so an earlier run's tables stay as they are.
/// Output (ATP_MIG): {prefix}inv, {prefix}line, {prefix}meter, {prefix}err, {prefix}text (doc: the
/// document's text-only rows), {prefix}run (one row per run: book, plug-in version, selection).
/// </summary>
internal static class Replay
{
    private const string AC = @"C:\Program Files\AutoCount\Accounting 2.2";
    private static readonly string PLUGIN_DIR = Environment.GetEnvironmentVariable("REPLAY_PLUGIN_DIR")
        ?? @"C:\Dev\Plugin\ATP\ServiceContractPhotocopier\bin\Debug";
    private const string MIG = "Data Source=localhost,1433;Initial Catalog=ATP_MIG;User ID=sa;Password=rs6663;";
    private const int YEAR = 2026, MONTH = 10;
    // REPLAY_TAG=rc: fast -> rprc_*, doc -> rprcd_* (the 1.5.0.17 baseline rpf_* / rp_* stays untouched)
    private static readonly string TAG = (Environment.GetEnvironmentVariable("REPLAY_TAG") ?? "").Trim();
    private static string FastPrefix { get { return TAG.Length > 0 ? "rp" + TAG + "_" : "rpf_"; } }
    private static string DocPrefix { get { return TAG.Length > 0 ? "rp" + TAG + "d_" : "rp_"; } }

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
        try { return Run(args); }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex); return 2; }
    }

    private static DataTable _inv, _line, _meter, _err, _text, _run;
    private static string _prefix;
    private static bool _doc;
    private static Dictionary<string, string> _itemDesc, _itemAcc;
    private static bool _descFromItem;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string[] args)
    {
        string book = args.Length > 0 ? args[0] : "AED_ATPNEW_REPLAY";
        string mode = args.Length > 1 ? args[1] : "fast";
        string sel = args.Length > 2 ? args[2] : "all";
        // Only a copy made for the replay: AED_ATPNEW_REPLAY, AED_ATPNEW_REPLAY17, ... -- never the book itself,
        // nor another copy kept for something else (AED_ATPNEW_ACCTEST, AED_ATPNEW_DIV17).
        if (book.Equals("AED_ATPNEW", StringComparison.OrdinalIgnoreCase)
            || !book.StartsWith("AED_ATPNEW_REPLAY", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Refusing to run on " + book + " -- use a replay copy (AED_ATPNEW_REPLAY*).");
        NewTables(DocPrefix); DataTable[] docT = { _inv, _line, _meter, _err, _text, _run };
        NewTables(FastPrefix); DataTable[] fastT = { _inv, _line, _meter, _err, _text, _run };
        if (mode == "init") { Create(docT, true); Create(fastT, true); Console.WriteLine("tables re-created"); return 0; }
        _doc = mode == "doc";
        _prefix = _doc ? DocPrefix : FastPrefix;
        NewTables(_prefix);

        DBSetting db = new DBSetting(DBServerType.SQL2000, "localhost,1433", "sa", "rs6663", book, false);
        string actual = Convert.ToString(db.ExecuteScalar("SELECT DB_NAME()"));
        if (!actual.Equals(book, StringComparison.OrdinalIgnoreCase)) throw new Exception("connected to " + actual);
        string pver = PluginVersion();
        Console.WriteLine("plug-in " + pver + " from " + PLUGIN_DIR + " on " + actual);
        if (_doc)
        {
            new AutoCount.Authentication.UserSession(db);
            if (!AutoCount.Authentication.UserSession.CurrentUserSession.Login("ADMIN", "ADMIN"))
                throw new Exception("AutoCount login failed");
        }

        // readings: new ItemMeterKey -> (prev, curr)
        Dictionary<long, decimal?[]> rd = new Dictionary<long, decimal?[]>();
        using (SqlConnection cn = new SqlConnection(MIG))
        {
            cn.Open();
            using (SqlCommand c = new SqlCommand(
                "SELECT k.new_key, r.prev_reading, r.curr_reading FROM dbo.stg_replay r " +
                "JOIN dbo.map_keys_AED_ATPNEW k ON k.kind = 'M' AND k.old_key = r.ItemMeterKey", cn))
            using (SqlDataReader x = c.ExecuteReader())
                while (x.Read())
                    rd[x.GetInt64(0)] = new decimal?[] {
                        x.IsDBNull(1) ? (decimal?)null : x.GetDecimal(1),
                        x.IsDBNull(2) ? (decimal?)null : x.GetDecimal(2) };
        }

        // item description + sales account (item group SalesCode, else the book's default SaleAccNo)
        _itemDesc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _itemAcc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string defAcc = "5000";
        try
        {
            string js = Convert.ToString(db.ExecuteScalar("SELECT CAST(Value AS nvarchar(max)) FROM dbo.Settings WHERE Name = 'DefaultAccount'"));
            int p = js.IndexOf("\"SaleAccNo\":\"");
            if (p >= 0) { p += 13; defAcc = js.Substring(p, js.IndexOf('"', p) - p); }
        }
        catch { }
        foreach (DataRow r in db.GetDataTable(
            "SELECT i.ItemCode, ISNULL(i.Description,'') AS D, ISNULL(g.SalesCode,'') AS A FROM dbo.Item i " +
            "LEFT JOIN dbo.ItemGroup g ON g.ItemGroup = i.ItemGroup", false).Rows)
        {
            string ic = Convert.ToString(r["ItemCode"]);
            _itemDesc[ic] = Convert.ToString(r["D"]).Trim();
            string a = Convert.ToString(r["A"]).Trim();
            _itemAcc[ic] = a.Length > 0 ? a : defAcc;
        }
        _descFromItem = ServiceContractPhotocopier.Data.PumsConfig.GetBool(db,
            ServiceContractPhotocopier.Data.PumsConfig.KEY_INVOICE_DESC_FROM_ITEM,
            ServiceContractPhotocopier.Data.PumsConfig.DEFAULT_INVOICE_DESC_FROM_ITEM);

        bool top = sel.StartsWith("top:"), slice = sel.StartsWith("slice:"), all = sel == "all", list = sel.StartsWith("list:");
        // Rental Consolidation: which contracts bill together (their machines share a consolidation)
        Dictionary<long, long> batchOf = ConsolBatches(db);
        string listIn = "";
        if (list || (!top && !slice && !all))
        {
            List<string> nos = new List<string>();
            if (list) { foreach (string no in sel.Substring(5).Split(',')) if (no.Trim().Length > 0) nos.Add(no.Trim()); }
            else nos.Add(sel);
            // a contract of a consolidation brings the rest of its batch with it
            List<string> q = new List<string>();
            foreach (DataRow r in db.GetDataTable("SELECT ContractKey, ContractNo FROM dbo.zSCP2_Contract WHERE CreatedBy = N'MIGRATION'", false).Rows)
            {
                long k = Convert.ToInt64(r["ContractKey"]);
                if (nos.Contains(Convert.ToString(r["ContractNo"]))) { long b; if (batchOf.TryGetValue(k, out b)) nos.Add("#" + b); }
            }
            foreach (DataRow r in db.GetDataTable("SELECT ContractKey, ContractNo FROM dbo.zSCP2_Contract WHERE CreatedBy = N'MIGRATION'", false).Rows)
            {
                long k = Convert.ToInt64(r["ContractKey"]), b;
                string no = Convert.ToString(r["ContractNo"]);
                if (nos.Contains(no) || (batchOf.TryGetValue(k, out b) && nos.Contains("#" + b)))
                    q.Add("N'" + no.Replace("'", "''") + "'");
            }
            if (q.Count == 0) q.Add("N''");
            listIn = " AND ContractNo IN (" + string.Join(",", q.ToArray()) + ")";
            list = true;
        }
        // What the Meter Invoice Run would never bill in October: a contract the plug-in retires on its next
        // load (expiry month over -- ScpMigrations_Cls expiry auto-retire, cutoff the 1st of this month), one
        // already inactive, and one that has not started by the end of the period (ScpBillingRows NotStarted).
        DataTable contracts = db.GetDataTable(
            "SELECT " + (top ? "TOP " + int.Parse(sel.Substring(4)) + " " : "") +
            "ContractKey, ContractNo, DebtorCode, " +
            "CASE WHEN ISNULL(Inactive,'N') = 'Y' THEN 'SKIP INACTIVE' " +
            "     WHEN ServiceExpiryDate < DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1) THEN 'SKIP AUTO_RETIRED' " +
            "     WHEN ServiceStartDate > '" + new DateTime(YEAR, MONTH, DateTime.DaysInMonth(YEAR, MONTH)).ToString("yyyy-MM-dd") + "' THEN 'SKIP NOT_STARTED' " +
            "     ELSE '' END AS Skip " +
            "FROM dbo.zSCP2_Contract WHERE CreatedBy = N'MIGRATION'" +
            (list ? listIn : "") +
            " ORDER BY ContractKey", false);
        int si = 0, sn = 1;
        if (slice) { string[] p = sel.Substring(6).Split('/'); si = int.Parse(p[0]); sn = int.Parse(p[1]); }

        string grp = ScpBillingRows.GroupingMode(db);
        string logPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
            "progress_" + mode + (slice ? "_" + si : "") + ".log");
        File.WriteAllText(logPath, "");
        List<long> keys = new List<long>();
        int done = 0, idx = -1;
        DateTime t0 = DateTime.Now;
        // the batch's members (billable ones) and the position of its first contract, for slicing
        Dictionary<long, List<long>> batchMembers = new Dictionary<long, List<long>>();
        Dictionary<long, int> batchFirst = new Dictionary<long, int>();
        Dictionary<long, string> noOf = new Dictionary<long, string>();
        {
            int i0 = -1;
            foreach (DataRow c in contracts.Rows)
            {
                i0++;
                long ck = Convert.ToInt64(c["ContractKey"]);
                noOf[ck] = Convert.ToString(c["ContractNo"]);
                long b;
                if (!batchOf.TryGetValue(ck, out b)) continue;
                if (!batchFirst.ContainsKey(b)) batchFirst[b] = i0;
                if (Convert.ToString(c["Skip"]).Length > 0) continue;
                if (!batchMembers.ContainsKey(b)) batchMembers[b] = new List<long>();
                batchMembers[b].Add(ck);
            }
        }
        HashSet<long> batchDone = new HashSet<long>();
        foreach (DataRow c in contracts.Rows)
        {
            idx++;
            long ck = Convert.ToInt64(c["ContractKey"]);
            string cno = Convert.ToString(c["ContractNo"]);
            long bk;
            bool inBatch = batchOf.TryGetValue(ck, out bk);
            // a batch is billed in the slice of its first contract, by every member at once
            if (slice && (inBatch ? batchFirst[bk] % sn != si : idx % sn != si)) continue;
            keys.Add(ck);
            DateTime c0 = DateTime.Now;
            string skip = Convert.ToString(c["Skip"]);
            if (skip.Length > 0) { Err(ck, cno, "", skip); done++; continue; }
            if (inBatch)
            {
                if (!batchDone.Add(bk)) { done++; continue; }
                List<long> members = batchMembers.ContainsKey(bk) ? batchMembers[bk] : new List<long> { ck };
                try { Batch(db, members, noOf, rd, grp, keys); }
                catch (Exception ex) { foreach (long m in members) Err(m, noOf[m], "", "BATCH " + ex.GetType().Name + ": " + First(ex.Message)); }
            }
            else
            {
                try { One(db, ck, cno, rd, grp); }
                catch (Exception ex) { Err(ck, cno, "", ex.GetType().Name + ": " + First(ex.Message)); }
            }
            done++;
            File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss") + " " + done + " " + cno + " " +
                (DateTime.Now - c0).TotalMilliseconds.ToString("0") + "ms\r\n");
        }
        DataRow run = _run.NewRow();
        run["RunAt"] = t0; run["Book"] = actual; run["PluginVersion"] = pver; run["PluginDir"] = Cut(PLUGIN_DIR, 400);
        run["Mode"] = mode; run["Sel"] = Cut(sel, 1000); run["Contracts"] = done; run["Invoices"] = _inv.Rows.Count;
        run["Errors"] = _err.Rows.Count; run["Seconds"] = (int)(DateTime.Now - t0).TotalSeconds;
        _run.Rows.Add(run);
        Save(keys, all);
        Console.WriteLine(mode + " " + sel + ": " + done + " contracts, " + _inv.Rows.Count + " invoices, " +
                          _line.Rows.Count + " lines, " + _err.Rows.Count + " errors, " +
                          (DateTime.Now - t0).TotalSeconds.ToString("0") + "s");
        return 0;
    }

    /// <summary>The plug-in build actually loaded: its file version (1.5.0.17), else the assembly version.</summary>
    private static string PluginVersion()
    {
        Assembly a = typeof(ScpInvoiceBuilder).Assembly;
        try
        {
            string fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(a.Location).FileVersion;
            if (!string.IsNullOrEmpty(fv)) return fv;
        }
        catch { }
        return a.GetName().Version.ToString();
    }

    /// <summary>Contracts that bill together: ContractKey -> batch id, for every contract with a machine in an active
    /// Rental Consolidation, joined through the consolidations they share (a contract can be in only one batch).</summary>
    private static Dictionary<long, long> ConsolBatches(DBSetting db)
    {
        Dictionary<long, long> parent = new Dictionary<long, long>();
        Func<long, long> find = null;
        find = delegate(long x) { long p; if (!parent.TryGetValue(x, out p) || p == x) return x; long r = find(p); parent[x] = r; return r; };
        DataTable t;
        try
        {
            t = db.GetDataTable("SELECT DISTINCT ci.ConsolKey, i.ContractKey FROM dbo.zSCP2_RentalConsolItem ci " +
                                "JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey AND rc.Active = 'Y' " +
                                "JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey", false);
        }
        catch { return new Dictionary<long, long>(); }   // a copy without the tables: no consolidations
        foreach (DataRow r in t.Rows)
        {
            long a = -Convert.ToInt64(r["ConsolKey"]), b = Convert.ToInt64(r["ContractKey"]);
            if (!parent.ContainsKey(a)) parent[a] = a;
            if (!parent.ContainsKey(b)) parent[b] = b;
            long ra = find(a), rb = find(b);
            if (ra != rb) parent[rb] = ra;
        }
        Dictionary<long, long> batch = new Dictionary<long, long>();
        foreach (long k in new List<long>(parent.Keys)) if (k > 0) batch[k] = find(k);
        Console.WriteLine("consolidation batches: " + new HashSet<long>(batch.Values).Count + " (" + batch.Count + " contracts)");
        return batch;
    }

    /// <summary>The contracts of one consolidation batch, billed in ONE Build -- what the Meter Invoice Run does with
    /// a day's rows. Each job is kept under its contract, the consolidated one under -ConsolKey.</summary>
    private static void Batch(DBSetting db, List<long> members, Dictionary<long, string> noOf,
                              Dictionary<long, decimal?[]> rd, string grp, List<long> keys)
    {
        Dictionary<string, List<decimal[]>> ladders = null;
        DataTable rows = null;
        foreach (long ck in members)
        {
            Dictionary<string, List<decimal[]>> l;
            DataTable t = ScpBillingRows.ForContract(db, ck, YEAR, MONTH, out l);
            if (rows == null) { rows = t; ladders = l; }
            else foreach (DataRow r in t.Rows) rows.ImportRow(r);
        }
        if (rows == null) return;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = BillRows(db, rows, ladders, rd, grp, members[0], noOf[members[0]]);
        if (jobs == null) return;
        Dictionary<long, int> jn = new Dictionary<long, int>();
        foreach (KeyValuePair<string, MeterInvoiceGenerator.InvoiceJob> kv in jobs)
        {
            MeterInvoiceGenerator.InvoiceJob j = kv.Value;
            long ck; string cno;
            if (j.ConsolKey > 0) { ck = -j.ConsolKey; cno = j.ConsolCode; if (!keys.Contains(ck)) keys.Add(ck); }
            else
            {
                ck = j.Lines.Count > 0 ? j.Lines[0].ContractKey : members[0];
                if (!noOf.TryGetValue(ck, out cno)) cno = "";
            }
            int n;
            jn.TryGetValue(ck, out n);
            jn[ck] = ++n;
            Job(db, ck, cno, n, j);
        }
    }

    /// <summary>The in-memory readings, the open waives, Recalc and Build -- the same for one contract or a batch.</summary>
    private static Dictionary<string, MeterInvoiceGenerator.InvoiceJob> BillRows(DBSetting db, DataTable rows,
        Dictionary<string, List<decimal[]>> ladders, Dictionary<long, decimal?[]> rd, string grp, long ck, string cno)
    {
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
                r["LastReadDate"] = new DateTime(YEAR, MONTH - 1, 30);
                r["LastAuditDate"] = new DateTime(YEAR, MONTH, 25);
                r["EntrySource"] = "MANUAL";
                read.Add(r);
            }
            r["Sel"] = true;
            visible.Add(r);
        }
        ScpBillingRows.ApplyOpenWaives(db, rows, YEAR, MONTH);
        foreach (DataRow r in read) ScpBillingRows.Recalc(r, ladders, YEAR, MONTH);
        int already; Dictionary<long, string> snaps; string bt, bm;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(
            db, rows, visible, ladders, YEAR, MONTH, grp, out already, out snaps, out bt, out bm);
        if (jobs == null) Err(ck, cno, "", "REFUSED " + bt + ": " + First(bm));
        return jobs;
    }

    private static void One(DBSetting db, long ck, string cno, Dictionary<long, decimal?[]> rd, string grp)
    {
        Dictionary<string, List<decimal[]>> ladders;
        DataTable rows = ScpBillingRows.ForContract(db, ck, YEAR, MONTH, out ladders);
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
                r["LastReadDate"] = new DateTime(YEAR, MONTH - 1, 30);
                r["LastAuditDate"] = new DateTime(YEAR, MONTH, 25);
                r["EntrySource"] = "MANUAL";
                read.Add(r);
            }
            r["Sel"] = true;
            visible.Add(r);
        }
        // 1.5.0.17: the open waive entries due by the reading's own date (LastAuditDate above), as the Meter
        // Reading screen refreshes them (MeterReadingIntegration_Form.RefreshWaives), then the row's money.
        ScpBillingRows.ApplyOpenWaives(db, rows, YEAR, MONTH);
        foreach (DataRow r in read) ScpBillingRows.Recalc(r, ladders, YEAR, MONTH);

        int already; Dictionary<long, string> snaps; string bt, bm;
        Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(
            db, rows, visible, ladders, YEAR, MONTH, grp, out already, out snaps, out bt, out bm);
        if (jobs == null) { Err(ck, cno, "", "REFUSED " + bt + ": " + First(bm)); return; }

        int jn = 0;
        foreach (KeyValuePair<string, MeterInvoiceGenerator.InvoiceJob> kv in jobs)
        {
            jn++;
            Job(db, ck, cno, jn, kv.Value);
        }
    }

    /// <summary>One invoice job: its meters, the printed lines (fast or doc) and the invoice row.</summary>
    private static void Job(DBSetting db, long ck, string cno, int jn, MeterInvoiceGenerator.InvoiceJob j)
    {
        {
            // The same split MeterInvoiceGenerator.Run makes before it builds a document.
            List<MeterBillLine> billable = new List<MeterBillLine>();
            foreach (MeterBillLine ln in j.Lines)
            {
                bool bill = ln.Charge > 0m || ln.AlwaysBill || ln.NewMoneyRules
                            || (ln.IsRental && !string.IsNullOrEmpty(ln.StrategyNote));
                Meter(ck, jn, ln, bill);
                if (bill) billable.Add(ln);
            }
            if (billable.Count == 0) return;

            DateTime docDate = j.DocDate ?? new DateTime(YEAR, MONTH, 28);
            decimal total = 0m; int nlines = 0;
            try
            {
                if (_doc) DocLines(db, ck, jn, j, docDate, billable, ref total, ref nlines);
                else FastLines(db, ck, jn, j, billable, ref total, ref nlines);
            }
            catch (Exception ex) { Err(ck, cno, j.Label, (_doc ? "BuildInvoice " : "Fold ") + ex.GetType().Name + ": " + First(ex.Message)); return; }

            DataRow iv = _inv.NewRow();
            iv["ContractKey"] = ck; iv["ContractNo"] = cno; iv["job"] = jn; iv["Label"] = Cut(j.Label, 200);
            iv["DebtorCode"] = j.DebtorCode; iv["RefDocNo"] = Cut(j.RefDocNo, 100); iv["DocDate"] = docDate;
            iv["Lines"] = nlines; iv["Total"] = total;
            iv["Consol"] = j.ConsolKey > 0 ? j.ConsolCode : "";
            iv["Description"] = Cut(j.Description, 200);
            _inv.Rows.Add(iv);
        }
    }

    /// <summary>The real document: BuildInvoice, never saved.</summary>
    private static void DocLines(DBSetting db, long ck, int jn, MeterInvoiceGenerator.InvoiceJob j, DateTime docDate,
                                 List<MeterBillLine> billable, ref decimal total, ref int nlines)
    {
        AutoCount.Invoicing.Sales.Invoice.Invoice doc =
            ScpInvoiceBuilder.BuildInvoice(db, j.DebtorCode, j.RefDocNo, j.Description, docDate, docDate, billable);
        int ti = 0;
        foreach (DataRow d in doc.DataTableDetail.Rows)
        {
            if (d.RowState == DataRowState.Deleted) continue;
            if (d["ItemCode"] == DBNull.Value || Convert.ToString(d["ItemCode"]).Length == 0)
            {
                // a text-only row: the readings, "Meter Usage : 678 (5423/8)", "Waive Meter Usage : 32", ...
                DataRow t = _text.NewRow();
                t["ContractKey"] = ck; t["job"] = jn; t["seq"] = ++ti; t["AfterLine"] = nlines;
                t["Text"] = Cut(Str(d["Description"]), 1000);
                _text.Rows.Add(t);
                continue;
            }
            decimal sub = Dec(d["SubTotal"]);
            total += sub; nlines++;
            Line(ck, jn, nlines, Str(d["ItemCode"]), Str(d["Description"]), Dec(d["Qty"]), Dec(d["UnitPrice"]),
                 sub, Str(d["TaxCode"]), Dec(d["Tax"]), Str(d["AccNo"]), "");
        }
    }

    /// <summary>The same lines without a document: each folded row's money set as BuildInvoice sets
    /// it (ScpInvoiceBuilder.cs, the charge row and the band rows).</summary>
    private static void FastLines(DBSetting db, long ck, int jn, MeterInvoiceGenerator.InvoiceJob j,
                                  List<MeterBillLine> billable, ref decimal total, ref int nlines)
    {
        ScpLineTax tax = ScpLineTax.ForDebtor(db, j.DebtorCode);
        List<ScpFoldedLine> rows = ScpInvoiceLayout.Fold(db, billable);
        foreach (ScpFoldedLine row in rows)
        {
            MeterBillLine ln = row.Leader;
            bool minBilled = ln.UseMin;
            string item = ln.ACItemCode ?? "";
            string idesc;
            string baseText = _descFromItem && item.Length > 0 && _itemDesc.TryGetValue(item, out idesc) && idesc.Length > 0
                ? idesc
                : (!string.IsNullOrEmpty(ln.MeterTypeName) ? ln.MeterTypeName.Trim()
                   : (!string.IsNullOrEmpty(ln.MeterTypeCode) ? ln.MeterTypeCode.Trim() : ln.ItemName));
            string composed = ScpInvoiceBuilder.ComposeFoldedDescription(row, baseText) ?? "";
            int br = composed.IndexOf("\r\n");
            string desc = br >= 0 ? composed.Substring(0, br) : composed;
            string code = tax.CodeFor(item);
            string acc;
            if (!_itemAcc.TryGetValue(item, out acc)) acc = "?";

            decimal qty = row.PrintQty, price = row.PrintUnitPrice;
            decimal amount = R2(qty * price);
            bool oldDiscount = ln.RebatePct > 0m && !ln.NewMoneyRules;
            if (!(row.IsMerged && (ln.IsCommittedMin || ln.IsWaiveMeter))
                && !(minBilled || ln.IsFlat || ln.BillCopies <= 0m))
            {
                if (oldDiscount) amount = R2(qty * price * (1m - ln.RebatePct / 100m));
                if (row.IsMerged) amount = row.PrintAmount;
            }
            List<decimal[]> bands = row.Bands;
            if (bands != null && !minBilled)
            {
                for (int bi = 0; bi < bands.Count; bi++)
                {
                    decimal ba = oldDiscount ? R2(bands[bi][0] * bands[bi][1] * (1m - ln.RebatePct / 100m)) : bands[bi][2];
                    total += ba; nlines++;
                    Line(ck, jn, nlines, item, desc + "  (Tier " + (bi + 1) + ")", bands[bi][0], bands[bi][1], ba,
                         code, 0m, acc, row.IsMerged ? "M" : "");
                }
                continue;
            }
            if (bands == null && ln.TierBandsAreGroup && !row.IsMerged && !minBilled && ln.BillCopies > 0m)
                amount = row.PrintAmount;
            // Rental Consolidation, one total line: the rents added up, stated (BuildInvoice sets SubTotal)
            if (row.IsMerged && ln.ConsolKey > 0 && ln.ConsolLineMode == ScpRentalConsol.LINE_TOTAL
                && ln.IsFlat && !ln.IsWaiveMeter && !ln.IsCommittedMin)
                amount = row.PrintAmount;
            total += amount; nlines++;
            Line(ck, jn, nlines, item, desc, qty, price, amount, code, 0m, acc, row.IsMerged ? "M" : "");
        }
    }

    private static decimal R2(decimal v) { return Math.Round(v, 2, MidpointRounding.AwayFromZero); }

    private static void Line(long ck, int jn, int seq, string item, string desc, decimal qty, decimal price, decimal sub,
                             string tax, decimal taxAmt, string acc, string flag)
    {
        DataRow o = _line.NewRow();
        o["ContractKey"] = ck; o["job"] = jn; o["seq"] = seq; o["ItemCode"] = item; o["Description"] = Cut(desc, 300);
        o["Qty"] = qty; o["UnitPrice"] = price; o["SubTotal"] = sub; o["TaxCode"] = tax; o["Tax"] = taxAmt;
        o["AccNo"] = acc; o["Flag"] = flag;
        _line.Rows.Add(o);
    }

    private static void Meter(long ck, int jn, MeterBillLine ln, bool bill)
    {
        DataRow m = _meter.NewRow();
        m["ContractKey"] = ck; m["job"] = jn; m["ItemMeterKey"] = ln.ItemMeterKey; m["ItemKey"] = ln.ItemKey;
        m["MeterTypeCode"] = ln.MeterTypeCode; m["ACItemCode"] = ln.ACItemCode;
        m["Last"] = ln.Last; m["Curr"] = ln.Current; m["Usage"] = ln.Usage; m["BillCopies"] = ln.BillCopies;
        m["Rate"] = ln.EffUnitPrice; m["Charge"] = ln.Charge; m["Billable"] = bill ? "Y" : "N";
        m["IsFlat"] = ln.IsFlat ? "Y" : "N"; m["Note"] = Cut(ln.StrategyNote ?? "", 400);
        m["RentalToN"] = ln.RentalToN; m["MeterTypeName"] = Cut(ln.MeterTypeName ?? "", 200);
        // 1.5.0.17: the counted usage before "divide by N", the divisor, and the waive asked for / taken off
        m["RawUsage"] = ln.RawUsage; m["UsageDivisor"] = ln.UsageDivisor;
        m["WaiveQty"] = ln.WaiveQty; m["WaivedQty"] = ln.WaivedQty; m["WaiveReason"] = Cut(ln.WaiveReason ?? "", 200);
        _meter.Rows.Add(m);
    }

    private static void Err(long ck, string cno, string label, string msg)
    {
        DataRow e = _err.NewRow();
        e["ContractKey"] = ck; e["ContractNo"] = cno; e["Label"] = Cut(label, 200); e["Message"] = Cut(msg, 1000);
        _err.Rows.Add(e);
        Console.WriteLine("  ERR " + cno + " " + label + " " + msg);
    }

    private static void NewTables(string prefix)
    {
        _inv = T(prefix + "inv", "ContractKey:long", "ContractNo:s", "job:int", "Label:s", "DebtorCode:s", "RefDocNo:s",
                 "DocDate:dt", "Lines:int", "Total:dec", "Consol:s", "Description:s");
        _line = T(prefix + "line", "ContractKey:long", "job:int", "seq:int", "ItemCode:s", "Description:s", "Qty:dec",
                  "UnitPrice:dec", "SubTotal:dec", "TaxCode:s", "Tax:dec", "AccNo:s", "Flag:s");
        _meter = T(prefix + "meter", "ContractKey:long", "job:int", "ItemMeterKey:long", "ItemKey:long", "MeterTypeCode:s",
                   "ACItemCode:s", "Last:dec", "Curr:dec", "Usage:dec", "BillCopies:dec", "Rate:dec", "Charge:dec",
                   "Billable:s", "IsFlat:s", "Note:s", "RentalToN:int", "MeterTypeName:s",
                   "RawUsage:dec", "UsageDivisor:dec", "WaiveQty:dec", "WaivedQty:dec", "WaiveReason:s");
        _err = T(prefix + "err", "ContractKey:long", "ContractNo:s", "Label:s", "Message:s");
        _text = T(prefix + "text", "ContractKey:long", "job:int", "seq:int", "AfterLine:int", "Text:s");
        _run = T(prefix + "run", "RunAt:dt", "Book:s", "PluginVersion:s", "PluginDir:s", "Mode:s", "Sel:s",
                 "Contracts:int", "Invoices:int", "Errors:int", "Seconds:int");
    }

    private static DataTable T(string name, params string[] cols)
    {
        DataTable t = new DataTable(name);
        foreach (string c in cols)
        {
            string[] p = c.Split(':');
            Type ty = p[1] == "long" ? typeof(long) : p[1] == "int" ? typeof(int) : p[1] == "dec" ? typeof(decimal)
                    : p[1] == "dt" ? typeof(DateTime) : typeof(string);
            t.Columns.Add(p[0], ty);
        }
        return t;
    }

    private static string Def(DataTable t)
    {
        List<string> defs = new List<string>();
        foreach (DataColumn c in t.Columns)
        {
            Type ty = c.DataType;
            string s = ty == typeof(long) ? "bigint" : ty == typeof(int) ? "int" : ty == typeof(decimal) ? "decimal(19,6)"
                     : ty == typeof(DateTime) ? "datetime" : "nvarchar(1000)";
            defs.Add("[" + c.ColumnName + "] " + s);
        }
        return string.Join(", ", defs.ToArray());
    }

    private static void Create(DataTable[] ts, bool drop)
    {
        using (SqlConnection cn = new SqlConnection(MIG))
        {
            cn.Open();
            foreach (DataTable t in ts)
            {
                string sql = (drop ? "IF OBJECT_ID('dbo." + t.TableName + "') IS NOT NULL DROP TABLE dbo." + t.TableName + "; " : "") +
                             "IF OBJECT_ID('dbo." + t.TableName + "') IS NULL CREATE TABLE dbo." + t.TableName + " (" + Def(t) + ");";
                using (SqlCommand c = new SqlCommand(sql, cn)) c.ExecuteNonQuery();
                // a table made by an older replay.exe gets the columns added since (inv.Consol, inv.Description)
                foreach (DataColumn col in t.Columns)
                {
                    DataTable one = new DataTable(); one.Columns.Add(col.ColumnName, col.DataType);
                    string add = "IF COL_LENGTH('dbo." + t.TableName + "', '" + col.ColumnName + "') IS NULL ALTER TABLE dbo." +
                                 t.TableName + " ADD " + Def(one) + ";";
                    using (SqlCommand c = new SqlCommand(add, cn)) c.ExecuteNonQuery();
                }
            }
        }
    }

    /// <summary>Replace the processed contracts' rows (a full single-process run starts clean). The run
    /// table only grows: every run adds its row.</summary>
    private static void Save(List<long> keys, bool fullRun)
    {
        DataTable[] ts = { _inv, _line, _meter, _err, _text };
        Create(ts, fullRun);
        Create(new DataTable[] { _run }, false);
        using (SqlConnection cn = new SqlConnection(MIG))
        {
            cn.Open();
            if (!fullRun && keys.Count > 0)
            {
                for (int i = 0; i < keys.Count; i += 500)
                {
                    List<string> part = new List<string>();
                    for (int k = i; k < Math.Min(keys.Count, i + 500); k++) part.Add(keys[k].ToString());
                    foreach (DataTable t in ts)
                        using (SqlCommand c = new SqlCommand("DELETE FROM dbo." + t.TableName + " WHERE ContractKey IN (" +
                                                             string.Join(",", part.ToArray()) + ")", cn))
                            c.ExecuteNonQuery();
                }
            }
            List<DataTable> all = new List<DataTable>(ts);
            all.Add(_run);
            foreach (DataTable t in all)
                using (SqlBulkCopy bc = new SqlBulkCopy(cn))
                {
                    bc.DestinationTableName = "dbo." + t.TableName;
                    foreach (DataColumn c in t.Columns) bc.ColumnMappings.Add(c.ColumnName, c.ColumnName);
                    bc.BulkCopyTimeout = 600;
                    bc.WriteToServer(t);
                }
        }
    }

    private static string First(string s) { s = s ?? ""; int i = s.IndexOf('\n'); return (i >= 0 ? s.Substring(0, i) : s).Trim(); }
    private static string Cut(string s, int n) { s = s ?? ""; return s.Length <= n ? s : s.Substring(0, n); }
    private static string Str(object o) { return o == null || o == DBNull.Value ? "" : o.ToString(); }
    private static decimal Dec(object o) { decimal d; return o != null && o != DBNull.Value && decimal.TryParse(o.ToString(), out d) ? d : 0m; }
}
