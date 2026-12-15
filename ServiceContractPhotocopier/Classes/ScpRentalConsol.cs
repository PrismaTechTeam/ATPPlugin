using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using AutoCount.Data;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>
    /// One Rental Consolidation: several machines whose RENTAL goes out on one invoice to one
    /// customer, while each machine's copies stay on its own contract's invoice
    /// (zSCP2_RentalConsol + zSCP2_RentalConsolItem).
    /// </summary>
    public sealed class RentalConsol
    {
        public long Key;
        public string Code = "";
        public string Name = "";
        public string DebtorCode = "";
        public string RefNo = "";
        /// <summary>The invoice date's day in the billed month; null = the first machine's own rental date.</summary>
        public int? BillingDay;
        /// <summary>'M' one rental line per machine (default), 'T' one total line.</summary>
        public char LineMode = ScpRentalConsol.LINE_PER_MACHINE;
        public bool Active = true;
        public string Note = "";
        public string CreatedBy = "";
        public DateTime? CreatedAt;
        public string ModifiedBy = "";
        public DateTime? ModifiedAt;
        public List<RentalConsolMember> Members = new List<RentalConsolMember>();

        /// <summary>What the invoice's Ref carries: the RefNo, or the code when it has none.</summary>
        public string InvoiceRef { get { return (RefNo ?? "").Trim().Length > 0 ? RefNo.Trim() : (Code ?? "").Trim(); } }

        /// <summary>The name the customer reads; the code when it has none.</summary>
        public string DisplayName { get { return (Name ?? "").Trim().Length > 0 ? Name.Trim() : (Code ?? "").Trim(); } }
    }

    /// <summary>A machine of a consolidation, with what the screens show about it.</summary>
    public sealed class RentalConsolMember
    {
        public long ItemKey;
        public int Pos;
        /// <summary>What its rental line says after "MONTHLY RENTAL (n/N)"; "" = its own customer's name.</summary>
        public string LineText = "";
        // read-only facts, filled by the loaders
        public string ServiceItemNo = "";
        public string SerialNumber = "";
        public string Description = "";
        public long ContractKey;
        public string ContractNo = "";
        public string DebtorCode = "";
        public string DebtorName = "";
        public string RentalMeters = "";     // "RA_24 240.78" -- "" = the machine has no rental meter
        public bool Inactive;
        public DateTime? Expiry;
    }

    /// <summary>
    /// Rental Consolidation: the data, the rules, and the one billing step.
    ///
    /// <para><b>Why it exists.</b> Master Accounting bills "PPD MERSING" (CSSI 00002136 -- serial "RENTAL",
    /// not a machine) as ONE rental invoice to 3000-A0150, MR2610.0003: 26 lines of 240.78, one per
    /// school machine, while each school's black and colour copies are billed to the school itself
    /// (3000-A0151 ... A0174). In this plug-in one contract has one customer, so the 26 rentals would
    /// otherwise become 26 invoices to 26 schools.</para>
    ///
    /// <para><b>How it bills.</b> <see cref="Consolidate"/> is the LAST step of
    /// <see cref="ScpInvoiceJobs.Build"/>, after every strategy pass, so each rental is still worked
    /// out by its own contract's rules: price, n/N, accrual or prepayment, free months, the waive
    /// target, expiry. It then moves the finished RENTAL lines of the member machines -- and their
    /// WAIVE lines, which give that rent back and must stay with it -- onto one invoice per
    /// consolidation, to the consolidation's customer. Black / colour usage and committed minimums
    /// stay on the machine's own contract invoice. A job left with nothing is dropped.</para>
    ///
    /// <para>Nothing about the money changes here; only which invoice a line is on. Each line keeps
    /// its meter, so the period stamp stays per meter and deleting the consolidated invoice releases
    /// every machine (ScpBillingRows.ReconcileDeletedInvoices).</para>
    /// </summary>
    public static class ScpRentalConsol
    {
        public const char LINE_PER_MACHINE = 'M';
        public const char LINE_TOTAL = 'T';

        /// <summary>The invoice job key of a consolidation's invoice -- shared by Build and the run list.</summary>
        public const string JOB_PREFIX = "RC";

        /// <summary>Row columns (ScpBillingRows.NewTable): set on a member machine's rental and waive rows.</summary>
        public const string COL_KEY = "ConsolKey";
        public const string COL_NAME = "ConsolName";
        public const string COL_LINETEXT = "ConsolLineText";
        public const string COL_CODE = "ConsolCode";
        public const string COL_DEBTOR = "ConsolDebtor";
        public const string COL_DEBTORNAME = "ConsolDebtorName";
        /// <summary>The consolidation's billing day (0 = none) and the machine's place in it.</summary>
        public const string COL_DAY = "ConsolDay";
        public const string COL_POS = "ConsolPos";

        public static string JobKey(long consolKey) { return JOB_PREFIX + consolKey; }

        /// <summary>May the logged-in user add, change or delete consolidations? (Access right
        /// "RENTAL CONSOLIDATION EDIT".) Outside AutoCount (no session) nobody may.</summary>
        public static bool CanEdit()
        {
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                return s != null && s.AccessRight != null
                       && s.AccessRight.IsAccessible(AccessRightsConsts.CMD_EDIT_SCP_RENTAL_CONSOL);
            }
            catch { return false; }
        }

        public static bool IsJobKey(string jobKey)
        {
            if (string.IsNullOrEmpty(jobKey) || !jobKey.StartsWith(JOB_PREFIX, StringComparison.Ordinal)) return false;
            long k;
            return long.TryParse(jobKey.Substring(JOB_PREFIX.Length), out k) && k > 0;
        }

        public static long KeyOfJob(string jobKey)
        {
            if (!IsJobKey(jobKey)) return 0L;
            return long.Parse(jobKey.Substring(JOB_PREFIX.Length));
        }

        /// <summary>The invoice description: "Rental- [PPD MERSING]".</summary>
        public static string InvoiceDescription(RentalConsol c)
        {
            return "Rental- [" + (c == null ? "" : c.DisplayName) + "]";
        }

        // ───────────────────────────── rows ─────────────────────────────

        /// <summary>Does this billing row move with a consolidation: a machine's rental, or the
        /// waive that gives that rental back? Never a committed minimum, never a usage meter.</summary>
        public static bool RowMoves(DataRow r)
        {
            if (r == null) return false;
            bool waive = r.Table.Columns.Contains("IsWaive") && r["IsWaive"] != DBNull.Value && Convert.ToBoolean(r["IsWaive"]);
            if (waive) return true;
            bool flat = r.Table.Columns.Contains("IsFlat") && r["IsFlat"] != DBNull.Value && Convert.ToBoolean(r["IsFlat"]);
            if (!flat) return false;
            if (ScpBillingRows.IsCommitRow(r)) return false;
            return ScpStrategy.IsRentalRole(S(r["Role"]), S(r["MeterType"]));
        }

        /// <summary>The consolidation a row moves with (0 = none).</summary>
        public static long KeyOfRow(DataRow r)
        {
            if (r == null || !r.Table.Columns.Contains(COL_KEY)) return 0L;
            return D64(r[COL_KEY]);
        }

        /// <summary>
        /// Mark every member machine's rental and waive rows with its ACTIVE consolidation (key, name,
        /// line text). Called by ScpBillingRows.Load, so every screen that bills sees the same answer.
        /// A book without the tables (an old copy) simply has no consolidations.
        /// </summary>
        public static void Annotate(DBSetting db, DataTable rows)
        {
            if (rows == null || rows.Rows.Count == 0) return;
            EnsureColumns(rows);
            Dictionary<long, object[]> byItem = new Dictionary<long, object[]>();
            // Only a book WITHOUT the tables has no consolidations. Any other failure must stop the load:
            // carrying on would bill every member's rent to its own customer, and say nothing.
            if (TablesExist(db))
            {
                DataTable t = db.GetDataTable(
                    "SELECT ci.ItemKey, c.ConsolKey, c.ConsolName, c.ConsolCode, ISNULL(ci.LineText,'') AS LineText, " +
                    "       c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, ISNULL(c.BillingDay,0) AS BillingDay, ci.Pos " +
                    "FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol c ON c.ConsolKey = ci.ConsolKey " +
                    "LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode " +
                    "WHERE c.Active = 'Y'", false);
                foreach (DataRow x in t.Rows)
                {
                    string name = S(x["ConsolName"]).Trim();
                    if (name.Length == 0) name = S(x["ConsolCode"]).Trim();
                    byItem[D64(x["ItemKey"])] = new object[] { D64(x["ConsolKey"]), name, S(x["LineText"]).Trim(),
                        S(x["ConsolCode"]).Trim(), S(x["DebtorCode"]).Trim(), S(x["DebtorName"]).Trim(),
                        Convert.ToInt32(x["BillingDay"]), Convert.ToInt32(x["Pos"]) };
                }
                // Replace Machine: the member's place passed to the machine that replaced it, but the replaced machine
                // still bills its last month's rental -- on the same consolidated invoice, with the same line text and
                // position. (After that month the replacement window keeps it off every load.)
                if (byItem.Count > 0)
                    foreach (KeyValuePair<long, long> kv in ScpMachineReplace.PredecessorsOf(db, new List<long>(byItem.Keys)))
                        if (!byItem.ContainsKey(kv.Key)) byItem[kv.Key] = byItem[kv.Value];
            }
            foreach (DataRow r in rows.Rows)
            {
                object[] c;
                if (byItem.Count > 0 && RowMoves(r) && byItem.TryGetValue(D64(r["ItemKey"]), out c))
                {
                    r[COL_KEY] = (long)c[0];
                    r[COL_NAME] = (string)c[1];
                    r[COL_LINETEXT] = (string)c[2];
                    r[COL_CODE] = (string)c[3];
                    r[COL_DEBTOR] = (string)c[4];
                    r[COL_DEBTORNAME] = (string)c[5];
                    r[COL_DAY] = (int)c[6];
                    r[COL_POS] = (int)c[7];
                }
                else
                {
                    r[COL_KEY] = 0L;
                    r[COL_NAME] = "";
                    r[COL_LINETEXT] = "";
                    r[COL_CODE] = "";
                    r[COL_DEBTOR] = "";
                    r[COL_DEBTORNAME] = "";
                    r[COL_DAY] = 0;
                    r[COL_POS] = 0;
                }
            }
        }

        /// <summary>Does this book have the Rental Consolidation tables (the plug-in's migrations made them)?</summary>
        public static bool TablesExist(DBSetting db)
        {
            object o = db.ExecuteScalar("SELECT CASE WHEN OBJECT_ID('dbo.zSCP2_RentalConsol','U') IS NULL " +
                                        "OR OBJECT_ID('dbo.zSCP2_RentalConsolItem','U') IS NULL THEN 0 ELSE 1 END");
            return o != null && o != DBNull.Value && Convert.ToInt32(o) == 1;
        }

        /// <summary>The consolidation columns, added to a row table that does not have them yet.</summary>
        public static void EnsureColumns(DataTable rows)
        {
            if (rows == null) return;
            if (!rows.Columns.Contains(COL_KEY)) rows.Columns.Add(COL_KEY, typeof(long));
            if (!rows.Columns.Contains(COL_NAME)) rows.Columns.Add(COL_NAME, typeof(string));
            if (!rows.Columns.Contains(COL_LINETEXT)) rows.Columns.Add(COL_LINETEXT, typeof(string));
            if (!rows.Columns.Contains(COL_CODE)) rows.Columns.Add(COL_CODE, typeof(string));
            if (!rows.Columns.Contains(COL_DEBTOR)) rows.Columns.Add(COL_DEBTOR, typeof(string));
            if (!rows.Columns.Contains(COL_DEBTORNAME)) rows.Columns.Add(COL_DEBTORNAME, typeof(string));
            if (!rows.Columns.Contains(COL_DAY)) rows.Columns.Add(COL_DAY, typeof(int));
            if (!rows.Columns.Contains(COL_POS)) rows.Columns.Add(COL_POS, typeof(int));
        }

        /// <summary>The date the consolidated invoice takes by default, from its rows as the run list
        /// holds them -- the same rule <see cref="Consolidate"/> applies: the consolidation's billing
        /// day, else the first machine's own rental date (first in the consolidation's order).</summary>
        public static DateTime DefaultDocDate(List<DataRow> rows, int year, int month)
        {
            int dim = DateTime.DaysInMonth(year, month);
            DataRow first = null;
            int firstPos = int.MaxValue;
            foreach (DataRow r in rows)
            {
                if (KeyOfRow(r) <= 0) continue;
                if (r.Table.Columns.Contains("InvoicedDocNo") && S(r["InvoicedDocNo"]).Trim().Length > 0) continue;
                int day = r[COL_DAY] == DBNull.Value ? 0 : Convert.ToInt32(r[COL_DAY]);
                if (day >= 1) return new DateTime(year, month, Math.Min(day, dim));
                bool waive = r["IsWaive"] != DBNull.Value && Convert.ToBoolean(r["IsWaive"]);
                int pos = r[COL_POS] == DBNull.Value ? 0 : Convert.ToInt32(r[COL_POS]);
                if (!waive && pos < firstPos) { firstPos = pos; first = r; }
            }
            if (first != null) return ScpInvoiceJobs.DocDateFor(first, year, month, true);
            return new DateTime(year, month, Math.Min(28, dim));
        }

        // ───────────────────────────── the billing step ─────────────────────────────

        /// <summary>
        /// The last step of <see cref="ScpInvoiceJobs.Build"/>: the member machines' rental and waive
        /// lines leave their contract's job for one job per consolidation (key "RC" + ConsolKey).
        /// <paramref name="allRows"/> are the run's rows, used to date the invoice when the
        /// consolidation has no billing day of its own. Throws when the consolidations cannot be
        /// read -- billing those rentals to the machines' own customers instead would be wrong.
        /// </summary>
        public static void Consolidate(DBSetting db, Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs,
                                       DataTable allRows, int genYear, int genMonth)
        {
            if (jobs == null || jobs.Count == 0) return;
            HashSet<long> wanted = new HashSet<long>();
            foreach (MeterInvoiceGenerator.InvoiceJob j in jobs.Values)
            {
                if (j.ConsolKey > 0) continue;
                foreach (MeterBillLine ln in j.Lines)
                    if (LineMoves(ln)) wanted.Add(ln.ConsolKey);
            }
            if (wanted.Count == 0) return;

            Dictionary<long, RentalConsol> consols = LoadByKeys(db, wanted, true);
            // The list was loaded with these consolidations. One deactivated or deleted since would leave
            // its rentals on each machine's own invoice while the list promised one invoice.
            List<string> gone = new List<string>();
            foreach (long k in wanted) if (!consols.ContainsKey(k)) gone.Add(k.ToString());
            if (gone.Count > 0)
                throw new InvalidOperationException("A rental consolidation was changed (deactivated or deleted) after this list was " +
                    "loaded. Refresh the list and generate again.");
            Dictionary<long, DataRow> rowByMeter = new Dictionary<long, DataRow>();
            if (allRows != null)
                foreach (DataRow r in allRows.Rows)
                {
                    long mk = D64(r["ItemMeterKey"]);
                    if (mk > 0 && !rowByMeter.ContainsKey(mk)) rowByMeter[mk] = r;
                }
            // The default line text: the machine's own customer's name (Master Accounting prints the school).
            Dictionary<string, string> debtorName = DebtorNames(db, jobs, wanted);

            Dictionary<long, List<MeterBillLine>> moved = new Dictionary<long, List<MeterBillLine>>();
            List<string> emptied = new List<string>();
            foreach (KeyValuePair<string, MeterInvoiceGenerator.InvoiceJob> kv in jobs)
            {
                MeterInvoiceGenerator.InvoiceJob j = kv.Value;
                if (j.ConsolKey > 0) continue;
                List<MeterBillLine> keep = new List<MeterBillLine>();
                foreach (MeterBillLine ln in j.Lines)
                {
                    RentalConsol c;
                    if (LineMoves(ln) && consols.TryGetValue(ln.ConsolKey, out c))
                    {
                        List<MeterBillLine> list;
                        if (!moved.TryGetValue(c.Key, out list)) { list = new List<MeterBillLine>(); moved[c.Key] = list; }
                        list.Add(ln);
                    }
                    else keep.Add(ln);
                }
                if (keep.Count == j.Lines.Count) continue;
                j.Lines = keep;
                if (keep.Count == 0) emptied.Add(kv.Key);
            }
            foreach (string k in emptied) jobs.Remove(k);

            foreach (KeyValuePair<long, List<MeterBillLine>> kv in moved)
            {
                RentalConsol c = consols[kv.Key];
                Dictionary<long, RentalConsolMember> member = new Dictionary<long, RentalConsolMember>();
                foreach (RentalConsolMember m in c.Members) member[m.ItemKey] = m;
                // Replace Machine: a replaced machine's last-month rental prints in its successor's place, with its line text
                foreach (KeyValuePair<long, long> pr in ScpMachineReplace.PredecessorsOf(db, new List<long>(member.Keys)))
                    if (!member.ContainsKey(pr.Key)) member[pr.Key] = member[pr.Value];
                List<MeterBillLine> lines = kv.Value;
                // Print order: the consolidation's own order, then the rent before its waive. Stable,
                // so a machine with two rental meters keeps them in the order they were billed.
                List<KeyValuePair<int, MeterBillLine>> idx = new List<KeyValuePair<int, MeterBillLine>>();
                for (int i = 0; i < lines.Count; i++) idx.Add(new KeyValuePair<int, MeterBillLine>(i, lines[i]));
                idx.Sort(delegate (KeyValuePair<int, MeterBillLine> a, KeyValuePair<int, MeterBillLine> b)
                {
                    int pa = member.ContainsKey(a.Value.ItemKey) ? member[a.Value.ItemKey].Pos : int.MaxValue;
                    int pb = member.ContainsKey(b.Value.ItemKey) ? member[b.Value.ItemKey].Pos : int.MaxValue;
                    if (pa != pb) return pa.CompareTo(pb);
                    int wa = a.Value.IsWaiveMeter ? 1 : 0, wb = b.Value.IsWaiveMeter ? 1 : 0;
                    if (wa != wb) return wa.CompareTo(wb);
                    return a.Key.CompareTo(b.Key);
                });
                List<MeterBillLine> ordered = new List<MeterBillLine>();
                foreach (KeyValuePair<int, MeterBillLine> p in idx)
                {
                    MeterBillLine ln = p.Value;
                    ln.ConsolLineMode = c.LineMode;
                    ln.ConsolName = c.DisplayName;
                    RentalConsolMember m;
                    string text = member.TryGetValue(ln.ItemKey, out m) ? (m.LineText ?? "").Trim() : "";
                    ln.ConsolLineGroup = c.LineMode == LINE_TOTAL ? text : "";
                    if (text.Length == 0)
                    {
                        string dn;
                        if (debtorName.TryGetValue((ln.DebtorCode ?? "").Trim().ToUpperInvariant(), out dn)) text = dn;
                    }
                    ln.ConsolLineText = text;
                    ordered.Add(ln);
                }

                MeterInvoiceGenerator.InvoiceJob job = new MeterInvoiceGenerator.InvoiceJob();
                job.ConsolKey = c.Key;
                job.ConsolCode = c.Code;
                job.ConsolName = c.DisplayName;
                job.DebtorCode = c.DebtorCode;
                job.RefDocNo = c.InvoiceRef;
                job.Description = InvoiceDescription(c);
                job.Lines = ordered;
                job.DocDate = DocDateFor(c, ordered, rowByMeter, genYear, genMonth);
                job.Label = LabelFor(c, ordered);
                jobs[JobKey(c.Key)] = job;
            }
        }

        /// <summary>Does this finished line go to its machine's consolidation?</summary>
        public static bool LineMoves(MeterBillLine ln)
        {
            if (ln == null || ln.ConsolKey <= 0 || ln.ItemMeterKey <= 0) return false;
            if (ln.IsCommittedMin) return false;
            return ln.IsWaiveMeter || ln.IsRental;
        }

        /// <summary>The consolidated invoice's date: its billing day in the billed month, else the
        /// first machine's own rental date (the date its rental invoice would have carried).</summary>
        public static DateTime DocDateFor(RentalConsol c, List<MeterBillLine> lines,
                                          Dictionary<long, DataRow> rowByMeter, int genYear, int genMonth)
        {
            int dim = DateTime.DaysInMonth(genYear, genMonth);
            if (c != null && c.BillingDay.HasValue && c.BillingDay.Value >= 1)
                return new DateTime(genYear, genMonth, Math.Min(c.BillingDay.Value, dim));
            foreach (MeterBillLine ln in lines)
            {
                if (ln.IsWaiveMeter) continue;
                DataRow r;
                if (rowByMeter != null && rowByMeter.TryGetValue(ln.ItemMeterKey, out r))
                    return ScpInvoiceJobs.DocDateFor(r, genYear, genMonth, true);
            }
            return new DateTime(genYear, genMonth, Math.Min(28, dim));
        }

        /// <summary>What the preview and the progress dialog call the invoice.</summary>
        public static string LabelFor(RentalConsol c, List<MeterBillLine> lines)
        {
            HashSet<long> machines = new HashSet<long>();
            foreach (MeterBillLine ln in lines) if (!ln.IsWaiveMeter) machines.Add(ln.ItemKey);
            return c.DisplayName + " (" + c.Code + " -> " + c.DebtorCode + ", " + machines.Count +
                   (machines.Count == 1 ? " machine" : " machines") + ")";
        }

        private static Dictionary<string, string> DebtorNames(DBSetting db,
            Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs, HashSet<long> consols)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MeterInvoiceGenerator.InvoiceJob j in jobs.Values)
                foreach (MeterBillLine ln in j.Lines)
                    if (LineMoves(ln) && consols.Contains(ln.ConsolKey) && !string.IsNullOrEmpty(ln.DebtorCode))
                        codes.Add(ln.DebtorCode.Trim());
            if (codes.Count == 0) return map;
            List<string> q = new List<string>();
            foreach (string c in codes) q.Add("N'" + c.Replace("'", "''") + "'");
            try
            {
                DataTable t = db.GetDataTable("SELECT AccNo, ISNULL(CompanyName,'') AS CompanyName FROM dbo.Debtor WHERE AccNo IN (" +
                                              string.Join(",", q.ToArray()) + ")", false);
                foreach (DataRow r in t.Rows) map[S(r["AccNo"]).Trim().ToUpperInvariant()] = S(r["CompanyName"]).Trim();
            }
            catch { }
            return map;
        }

        // ───────────────────────────── load ─────────────────────────────

        /// <summary>Every consolidation, newest code order, with or without its members.</summary>
        public static List<RentalConsol> LoadAll(DBSetting db, bool withMembers)
        {
            List<RentalConsol> list = new List<RentalConsol>();
            DataTable t = db.GetDataTable("SELECT * FROM dbo.zSCP2_RentalConsol ORDER BY ConsolCode", false);
            Dictionary<long, RentalConsol> byKey = new Dictionary<long, RentalConsol>();
            foreach (DataRow r in t.Rows)
            {
                RentalConsol c = FromRow(r);
                list.Add(c);
                byKey[c.Key] = c;
            }
            if (withMembers && byKey.Count > 0) FillMembers(db, byKey, null);
            return list;
        }

        /// <summary>One consolidation with its members; null when it is gone.</summary>
        public static RentalConsol Load(DBSetting db, long key)
        {
            Dictionary<long, RentalConsol> m = LoadByKeys(db, new long[] { key }, false);
            RentalConsol c;
            return m.TryGetValue(key, out c) ? c : null;
        }

        /// <summary>The named consolidations with their members (only the active ones when asked).</summary>
        public static Dictionary<long, RentalConsol> LoadByKeys(DBSetting db, IEnumerable<long> keys, bool activeOnly)
        {
            Dictionary<long, RentalConsol> map = new Dictionary<long, RentalConsol>();
            List<string> ks = new List<string>();
            foreach (long k in keys) if (k > 0 && !ks.Contains(k.ToString())) ks.Add(k.ToString());
            if (ks.Count == 0) return map;
            DataTable t = db.GetDataTable("SELECT * FROM dbo.zSCP2_RentalConsol WHERE ConsolKey IN (" + string.Join(",", ks.ToArray()) + ")" +
                                          (activeOnly ? " AND Active = 'Y'" : ""), false);
            foreach (DataRow r in t.Rows)
            {
                RentalConsol c = FromRow(r);
                map[c.Key] = c;
            }
            if (map.Count > 0) FillMembers(db, map, null);
            return map;
        }

        /// <summary>A machine's facts for the edit screen: the machines of one contract (or the
        /// named ones), with their rental meters and the consolidation each is already in.</summary>
        public static DataTable MachinesOf(DBSetting db, long contractKey, IEnumerable<long> itemKeys)
        {
            string where;
            if (contractKey > 0) where = "i.ContractKey = " + contractKey;
            else
            {
                List<string> ks = new List<string>();
                if (itemKeys != null) foreach (long k in itemKeys) if (k > 0) ks.Add(k.ToString());
                if (ks.Count == 0) where = "1 = 0";
                else where = "i.ItemKey IN (" + string.Join(",", ks.ToArray()) + ")";
            }
            return db.GetDataTable(MemberSql(where) + " ORDER BY c.ContractNo, i.ServiceItemNo", false);
        }

        private static string MemberSql(string where)
        {
            return
                "SELECT i.ItemKey, i.ServiceItemNo, ISNULL(i.SerialNumber,'') AS SerialNumber, ISNULL(i.Description,'') AS Description, " +
                "       c.ContractKey, c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, " +
                "       CASE WHEN ISNULL(i.Inactive,'N') = 'Y' OR ISNULL(c.Inactive,'N') = 'Y' THEN 1 ELSE 0 END AS Inactive, " +
                "       COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) AS Expiry, " +
                "       ISNULL(STUFF((SELECT ', ' + m.MeterTypeCode + ' ' + CONVERT(varchar(30), CAST(CASE WHEN ISNULL(m.ChargesRate,0) <> 0 " +
                "                              THEN m.ChargesRate ELSE ISNULL(m.MinimumCharges,0) END AS decimal(18,2))) " +
                "              FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey AND " + RentalMeterSql("m") +
                "              ORDER BY m.MeterTypeCode FOR XML PATH('')), 1, 2, ''), '') AS RentalMeters, " +
                "       ISNULL(rc.ConsolKey, 0) AS InConsolKey, ISNULL(rc.ConsolCode, '') AS InConsolCode, ISNULL(rc.ConsolName, '') AS InConsolName " +
                "FROM dbo.zSCP2_Item i " +
                "JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode " +
                "LEFT JOIN dbo.zSCP2_RentalConsolItem rci ON rci.ItemKey = i.ItemKey " +
                "LEFT JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = rci.ConsolKey " +
                "WHERE ISNULL(i.IsGroupItem,'N') = 'N' AND " + where;
        }

        /// <summary>A machine's rental meter, as SQL: a flat rental -- not a waive, not a minimum.</summary>
        public static string RentalMeterSql(string alias)
        {
            return "(" + ScpStrategy.RentalRoleSql(alias) +
                   " AND EXISTS (SELECT 1 FROM dbo.zSCP_MeterType xt WHERE xt.MeterTypeCode = " + alias + ".MeterTypeCode " +
                   "             AND ISNULL(xt.IsFlatCharge,'N') = 'Y' AND ISNULL(xt.IsRentalWaive,'N') <> 'Y'))";
        }

        private static void FillMembers(DBSetting db, Dictionary<long, RentalConsol> byKey, string extraWhere)
        {
            List<string> ks = new List<string>();
            foreach (long k in byKey.Keys) ks.Add(k.ToString());
            DataTable t = db.GetDataTable(
                "SELECT ci.ConsolKey, ci.Pos, ISNULL(ci.LineText,'') AS LineText, x.* FROM dbo.zSCP2_RentalConsolItem ci " +
                "JOIN (" + MemberSql("1 = 1") + ") x ON x.ItemKey = ci.ItemKey " +
                "WHERE ci.ConsolKey IN (" + string.Join(",", ks.ToArray()) + ")" + (extraWhere ?? "") +
                " ORDER BY ci.ConsolKey, ci.Pos, x.ServiceItemNo", false);
            foreach (DataRow r in t.Rows)
            {
                RentalConsol c;
                if (!byKey.TryGetValue(D64(r["ConsolKey"]), out c)) continue;
                c.Members.Add(MemberFromRow(r));
            }
        }

        public static RentalConsolMember MemberFromRow(DataRow r)
        {
            RentalConsolMember m = new RentalConsolMember();
            m.ItemKey = D64(r["ItemKey"]);
            m.Pos = r.Table.Columns.Contains("Pos") && r["Pos"] != DBNull.Value ? Convert.ToInt32(r["Pos"]) : 0;
            m.LineText = r.Table.Columns.Contains("LineText") ? S(r["LineText"]).Trim() : "";
            m.ServiceItemNo = S(r["ServiceItemNo"]);
            m.SerialNumber = S(r["SerialNumber"]);
            m.Description = S(r["Description"]);
            m.ContractKey = D64(r["ContractKey"]);
            m.ContractNo = S(r["ContractNo"]);
            m.DebtorCode = S(r["DebtorCode"]);
            m.DebtorName = S(r["DebtorName"]);
            m.RentalMeters = S(r["RentalMeters"]);
            m.Inactive = r["Inactive"] != DBNull.Value && Convert.ToInt32(r["Inactive"]) == 1;
            if (r["Expiry"] != DBNull.Value) m.Expiry = Convert.ToDateTime(r["Expiry"]);
            return m;
        }

        private static RentalConsol FromRow(DataRow r)
        {
            RentalConsol c = new RentalConsol();
            c.Key = D64(r["ConsolKey"]);
            c.Code = S(r["ConsolCode"]).Trim();
            c.Name = S(r["ConsolName"]).Trim();
            c.DebtorCode = S(r["DebtorCode"]).Trim();
            c.RefNo = S(r["RefNo"]).Trim();
            if (r["BillingDay"] != DBNull.Value) c.BillingDay = Convert.ToInt32(r["BillingDay"]);
            string lm = S(r["LineMode"]).Trim().ToUpperInvariant();
            c.LineMode = lm == "T" ? LINE_TOTAL : LINE_PER_MACHINE;
            c.Active = S(r["Active"]).Trim().ToUpperInvariant() != "N";
            c.Note = S(r["Note"]);
            c.CreatedBy = S(r["CreatedBy"]);
            if (r["CreatedAt"] != DBNull.Value) c.CreatedAt = Convert.ToDateTime(r["CreatedAt"]);
            c.ModifiedBy = S(r["ModifiedBy"]);
            if (r["ModifiedAt"] != DBNull.Value) c.ModifiedAt = Convert.ToDateTime(r["ModifiedAt"]);
            return c;
        }

        // ───────────────────────────── rules + save ─────────────────────────────

        /// <summary>What is wrong with this consolidation, one sentence per problem; empty = it can be saved.
        /// The debtor must exist, a machine can be in one consolidation only, and every machine must
        /// have a rental meter (there is nothing else to consolidate).</summary>
        public static List<string> Validate(DBSetting db, RentalConsol c)
        {
            List<string> errs = new List<string>();
            if (c == null) { errs.Add("Nothing to save."); return errs; }
            string code = (c.Code ?? "").Trim();
            if (code.Length == 0) errs.Add("Code is required.");
            else if (code.Length > 30) errs.Add("Code can be at most 30 characters.");
            else
            {
                object o = db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_RentalConsol WHERE ConsolCode = ? AND ConsolKey <> ?", code, c.Key);
                if (o != null && o != DBNull.Value && Convert.ToInt32(o) > 0) errs.Add("Code " + code + " is already used by another consolidation.");
            }
            if ((c.Name ?? "").Trim().Length == 0) errs.Add("Name is required -- the invoice prints it (\"Rental- [name]\").");
            else if (c.Name.Trim().Length > 100) errs.Add("Name can be at most 100 characters.");
            string debtor = (c.DebtorCode ?? "").Trim();
            if (debtor.Length == 0) errs.Add("Customer (the invoice debtor) is required.");
            else
            {
                object o = db.ExecuteScalar("SELECT COUNT(*) FROM dbo.Debtor WHERE AccNo = ?", debtor);
                if (o == null || o == DBNull.Value || Convert.ToInt32(o) == 0) errs.Add("Customer " + debtor + " does not exist in this book.");
            }
            if ((c.RefNo ?? "").Trim().Length > 30) errs.Add("Ref No can be at most 30 characters (the invoice's Ref).");
            if (c.BillingDay.HasValue && (c.BillingDay.Value < 1 || c.BillingDay.Value > 31)) errs.Add("Billing day must be 1 to 31, or blank.");
            if (c.LineMode != LINE_PER_MACHINE && c.LineMode != LINE_TOTAL) errs.Add("Line mode must be M (one line per machine) or T (one total line).");
            if ((c.Note ?? "").Length > 500) errs.Add("Note can be at most 500 characters.");

            List<long> keys = new List<long>();
            foreach (RentalConsolMember m in c.Members)
            {
                if (m.ItemKey <= 0) continue;
                if (keys.Contains(m.ItemKey)) { errs.Add(Name(m) + " is listed twice."); continue; }
                keys.Add(m.ItemKey);
                if ((m.LineText ?? "").Trim().Length > 60) errs.Add(Name(m) + ": the line text can be at most 60 characters.");
            }
            if (keys.Count == 0 && c.Active) errs.Add("Tick at least one machine -- an active consolidation needs machines.");
            if (keys.Count > 0)
            {
                string inList = string.Join(",", keys.ConvertAll(delegate (long k) { return k.ToString(); }).ToArray());
                DataTable other = db.GetDataTable(
                    "SELECT i.ServiceItemNo, rc.ConsolCode, rc.ConsolName FROM dbo.zSCP2_RentalConsolItem ci " +
                    "JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey " +
                    "WHERE ci.ItemKey IN (" + inList + ") AND ci.ConsolKey <> " + c.Key + " ORDER BY i.ServiceItemNo", false);
                foreach (DataRow r in other.Rows)
                    errs.Add(S(r["ServiceItemNo"]) + " is already in consolidation " + S(r["ConsolCode"]) +
                             (S(r["ConsolName"]).Trim().Length > 0 ? " (" + S(r["ConsolName"]).Trim() + ")" : "") +
                             " -- a machine can be in one consolidation only.");
                DataTable noRent = db.GetDataTable(
                    "SELECT i.ItemKey, i.ServiceItemNo FROM dbo.zSCP2_Item i WHERE i.ItemKey IN (" + inList + ") " +
                    "AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey AND " + RentalMeterSql("m") + ") " +
                    "ORDER BY i.ServiceItemNo", false);
                foreach (DataRow r in noRent.Rows)
                    errs.Add(S(r["ServiceItemNo"]) + " has no rental meter -- only a machine's rental can be consolidated.");
                // Replace Machine: a replaced machine's place belongs to the machine that replaced it
                foreach (MachineReplaceLink l in ScpMachineReplace.Links(db, 0))
                    if (keys.Contains(l.OldItemKey) && l.OldContractKey == l.NewContractKey && l.NewContractKey > 0)
                        errs.Add(l.OldNo + " was replaced by " + l.NewNo + " on " + l.ReplacedDate.ToString("dd/MM/yyyy") + " -- " + l.NewNo + " is the member now.");
                // Terms that tie a machine's rent to something billed elsewhere. They would be decided on
                // the consolidated invoice without what they depend on.
                DataTable tied = db.GetDataTable(
                    "SELECT i.ServiceItemNo, " +
                    "  CASE WHEN ISNULL(i.IsGroupItem,'N') = 'Y' THEN 'it is the contract''s group machine' " +
                    "       WHEN EXISTS (SELECT 1 FROM dbo.zSCP2_ItemMeter w WHERE w.ItemKey = i.ItemKey AND UPPER(ISNULL(w.MeterRole,'')) = 'WAIVE' " +
                    "                    AND (ISNULL(w.WaiveTargetAmount,0) > 0 OR ISNULL(w.WaivePartialThreshold,0) > 0)) " +
                    "            THEN 'its rental waive depends on its copies (waive target)' " +
                    "       WHEN EXISTS (SELECT 1 FROM dbo.zSCP2_Item i2 JOIN dbo.zSCP2_ItemMeter w2 ON w2.ItemKey = i2.ItemKey " +
                    "                    WHERE i2.ContractKey = i.ContractKey AND UPPER(ISNULL(w2.MeterRole,'')) = 'WAIVE' AND ISNULL(w2.CommitScope,'S') IN ('G','C')) " +
                    "            THEN 'its contract has a waive for a group of machines / the whole contract' " +
                    "       WHEN EXISTS (SELECT 1 FROM dbo.zSCP2_ContractStrategyRule sr WHERE sr.ContractKey = i.ContractKey " +
                    "                    AND sr.RuleKind IN ('" + ScpStrategy.TYPE_WAIVE_TARGET + "','" + ScpStrategy.TYPE_COMMIT_MIN + "')) " +
                    "            THEN 'its contract has a waive-target / committed-minimum strategy rule (they depend on the copies)' " +
                    "       WHEN OBJECT_ID('dbo.zSCP2_InterBillLink','U') IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.zSCP2_InterBillLink ibl " +
                    "                    WHERE ibl.EntityType = 'CONTRACT' AND ibl.LocalKey = i.ContractKey AND ibl.Status = 'LIVE') " +
                    "            THEN 'its contract is billed in Inter-Billing' " +
                    "       ELSE '' END AS Why " +
                    "FROM dbo.zSCP2_Item i WHERE i.ItemKey IN (" + inList + ") ORDER BY i.ServiceItemNo", false);
                foreach (DataRow r in tied.Rows)
                    if (S(r["Why"]).Length > 0) errs.Add(S(r["ServiceItemNo"]) + " cannot be consolidated: " + S(r["Why"]) + ".");
                if (c.LineMode == LINE_TOTAL)
                {
                    object dp = db.ExecuteScalar(
                        "SELECT COUNT(DISTINCT ISNULL(c.DeptNo,'') + '|' + ISNULL(c.ProjNo,'')) FROM dbo.zSCP2_Item i " +
                        "JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey WHERE i.ItemKey IN (" + inList + ")");
                    if (dp != null && dp != DBNull.Value && Convert.ToInt32(dp) > 1)
                        errs.Add("One total line carries ONE department / project, but these machines' contracts have different ones -- " +
                                 "use one line per machine, or one consolidation per department / project.");
                }
                object found = db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ItemKey IN (" + inList + ")");
                if (found != null && found != DBNull.Value && Convert.ToInt32(found) != keys.Count)
                    errs.Add("Some machines no longer exist -- reload the screen.");
            }
            return errs;
        }

        private static string Name(RentalConsolMember m)
        {
            return (m.ServiceItemNo ?? "").Trim().Length > 0 ? m.ServiceItemNo.Trim() : "Machine " + m.ItemKey;
        }

        /// <summary>Insert or update the consolidation and replace its members, in one transaction.
        /// Returns the key. Call <see cref="Validate"/> first; the database's own unique index on the
        /// machine is the last line of defence.</summary>
        public static long Save(DBSetting db, RentalConsol c, string user)
        {
            using (SqlConnection cn = new SqlConnection(db.ConnectionString))
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction("RentalConsol"))
                {
                    try
                    {
                        long key = c.Key;
                        SqlCommand h;
                        if (key <= 0)
                            h = new SqlCommand(
                                "INSERT INTO dbo.zSCP2_RentalConsol (ConsolCode, ConsolName, DebtorCode, RefNo, BillingDay, LineMode, Active, Note, CreatedBy, CreatedAt) " +
                                "VALUES (@code, @name, @debtor, @ref, @day, @mode, @active, @note, @by, GETDATE()); SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx);
                        else
                        {
                            h = new SqlCommand(
                                "UPDATE dbo.zSCP2_RentalConsol SET ConsolCode=@code, ConsolName=@name, DebtorCode=@debtor, RefNo=@ref, BillingDay=@day, " +
                                "LineMode=@mode, Active=@active, Note=@note, ModifiedBy=@by, ModifiedAt=GETDATE() WHERE ConsolKey=@key; " +
                                "SELECT CASE WHEN @@ROWCOUNT = 0 THEN CAST(0 AS bigint) ELSE @key END;", cn, tx);
                            h.Parameters.AddWithValue("@key", key);
                        }
                        h.Parameters.AddWithValue("@code", (c.Code ?? "").Trim());
                        h.Parameters.AddWithValue("@name", (c.Name ?? "").Trim());
                        h.Parameters.AddWithValue("@debtor", (c.DebtorCode ?? "").Trim());
                        h.Parameters.AddWithValue("@ref", (c.RefNo ?? "").Trim());
                        h.Parameters.AddWithValue("@day", c.BillingDay.HasValue ? (object)c.BillingDay.Value : DBNull.Value);
                        h.Parameters.AddWithValue("@mode", c.LineMode == LINE_TOTAL ? "T" : "M");
                        h.Parameters.AddWithValue("@active", c.Active ? "Y" : "N");
                        h.Parameters.AddWithValue("@note", string.IsNullOrEmpty(c.Note) ? (object)DBNull.Value : c.Note);
                        h.Parameters.AddWithValue("@by", user ?? "");
                        object k = h.ExecuteScalar();
                        key = Convert.ToInt64(k);
                        if (key <= 0) throw new InvalidOperationException("The consolidation was changed or deleted meanwhile -- reload it.");

                        using (SqlCommand del = new SqlCommand("DELETE FROM dbo.zSCP2_RentalConsolItem WHERE ConsolKey=@key", cn, tx))
                        {
                            del.Parameters.AddWithValue("@key", key);
                            del.ExecuteNonQuery();
                        }
                        int pos = 0;
                        foreach (RentalConsolMember m in c.Members)
                        {
                            if (m.ItemKey <= 0) continue;
                            pos++;
                            using (SqlCommand ins = new SqlCommand(
                                "INSERT INTO dbo.zSCP2_RentalConsolItem (ConsolKey, ItemKey, Pos, LineText) VALUES (@key, @item, @pos, @text)", cn, tx))
                            {
                                ins.Parameters.AddWithValue("@key", key);
                                ins.Parameters.AddWithValue("@item", m.ItemKey);
                                ins.Parameters.AddWithValue("@pos", m.Pos > 0 ? m.Pos : pos);
                                string text = (m.LineText ?? "").Trim();
                                ins.Parameters.AddWithValue("@text", text.Length == 0 ? (object)DBNull.Value : text);
                                ins.ExecuteNonQuery();
                            }
                        }
                        tx.Commit();
                        c.Key = key;
                        return key;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
        }

        /// <summary>Delete the consolidation and its members. Invoices already made stay as they are.</summary>
        public static void Delete(DBSetting db, long key)
        {
            db.ExecuteNonQuery("DELETE FROM dbo.zSCP2_RentalConsol WHERE ConsolKey = ?", key);
        }

        // ───────────────────────────── generate: the rest of a consolidation ─────────────────────────────

        /// <summary>A consolidation that is only partly in a run: the member machines left out.</summary>
        public sealed class Gap
        {
            public long ConsolKey;
            public string Name = "";
            /// <summary>Their rows, loaded but not ticked.</summary>
            public List<DataRow> Unticked = new List<DataRow>();
            /// <summary>Machines due this period whose rows are not loaded at all.</summary>
            public List<string> NotLoaded = new List<string>();
            public int Machines
            {
                get
                {
                    HashSet<long> m = new HashSet<long>();
                    foreach (DataRow r in Unticked) m.Add(D64(r["ItemKey"]));
                    return m.Count + NotLoaded.Count;
                }
            }
        }

        /// <summary>
        /// The consolidations the ticked rows (Sel) bill only part of. Generating them that way would
        /// split one invoice into two -- the rest would go out later on an invoice of its own -- so
        /// the screen asks first. A machine counts as left out when its rental (or waive) row is
        /// loaded and not ticked, or when it is due this period (active, not expired, not invoiced
        /// for the period) and not loaded at all.
        /// </summary>
        public static List<Gap> FindGaps(DBSetting db, DataTable rows, int year, int month)
        {
            if (rows == null || !rows.Columns.Contains(COL_KEY)) return new List<Gap>();
            List<DataRow> list = new List<DataRow>();
            foreach (DataRow r in rows.Rows) list.Add(r);
            return FindGaps(db, list, year, month);
        }

        /// <summary>The same over the rows a screen can bill (the ones on its list).</summary>
        public static List<Gap> FindGaps(DBSetting db, IList<DataRow> rows, int year, int month)
        {
            List<Gap> gaps = new List<Gap>();
            if (rows == null || rows.Count == 0 || !rows[0].Table.Columns.Contains(COL_KEY)) return gaps;
            Dictionary<long, Gap> byKey = new Dictionary<long, Gap>();
            Dictionary<long, HashSet<long>> loadedItems = new Dictionary<long, HashSet<long>>();
            foreach (DataRow r in rows)
            {
                long ck = KeyOfRow(r);
                if (ck <= 0) continue;
                HashSet<long> li;
                if (!loadedItems.TryGetValue(ck, out li)) { li = new HashSet<long>(); loadedItems[ck] = li; }
                li.Add(D64(r["ItemKey"]));
                bool sel = r["Sel"] != DBNull.Value && Convert.ToBoolean(r["Sel"]);
                if (sel && S(r["InvoicedDocNo"]).Trim().Length == 0 && !byKey.ContainsKey(ck))
                {
                    Gap g = new Gap();
                    g.ConsolKey = ck;
                    g.Name = S(r[COL_NAME]);
                    byKey[ck] = g;
                }
            }
            if (byKey.Count == 0) return gaps;
            foreach (DataRow r in rows)
            {
                long ck = KeyOfRow(r);
                Gap g;
                if (ck <= 0 || !byKey.TryGetValue(ck, out g)) continue;
                bool sel = r["Sel"] != DBNull.Value && Convert.ToBoolean(r["Sel"]);
                if (sel || S(r["InvoicedDocNo"]).Trim().Length > 0) continue;
                if (r.Table.Columns.Contains("NotStarted") && r["NotStarted"] != DBNull.Value && Convert.ToBoolean(r["NotStarted"])) continue;
                g.Unticked.Add(r);
            }
            // Members due this period and not on the screen at all -- asked of the same loader the
            // screens use, so a machine the screen would not bill (inactive, expired by the setting, a
            // prepaid rental not due, billed in Inter-Billing, already invoiced) is not counted as missing.
            List<string> missing = new List<string>();
            Dictionary<long, long> memberOf = new Dictionary<long, long>();
            foreach (DataRow r in db.GetDataTable("SELECT ConsolKey, ItemKey FROM dbo.zSCP2_RentalConsolItem WHERE ConsolKey IN (" +
                                                  string.Join(",", new List<long>(byKey.Keys).ConvertAll(delegate (long k) { return k.ToString(); }).ToArray()) + ")", false).Rows)
                memberOf[D64(r["ItemKey"])] = D64(r["ConsolKey"]);
            // Replace Machine: a member's predecessor in its last month is a member too
            foreach (KeyValuePair<long, long> kv in ScpMachineReplace.PredecessorsOf(db, new List<long>(memberOf.Keys)))
                if (!memberOf.ContainsKey(kv.Key)) memberOf[kv.Key] = memberOf[kv.Value];
            foreach (KeyValuePair<long, long> kv in memberOf)
            {
                HashSet<long> li;
                if (loadedItems.TryGetValue(kv.Value, out li) && li.Contains(kv.Key)) continue;
                missing.Add(kv.Key.ToString());
            }
            if (missing.Count > 0)
            {
                bool includeExpired = ServiceContractPhotocopier.Data.PumsConfig.GetBool(db,
                    ServiceContractPhotocopier.Data.PumsConfig.KEY_INCLUDE_EXPIRED_ITEMS,
                    ServiceContractPhotocopier.Data.PumsConfig.DEFAULT_INCLUDE_EXPIRED_ITEMS);
                string expiry = includeExpired ? "" :
                    " AND (COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) IS NULL OR COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) >= DATEFROMPARTS(" +
                    year + "," + month + ",1)) ";
                Dictionary<string, List<decimal[]>> ignored;
                DataTable due = ScpBillingRows.Load(db, year, month, ScpMachineReplace.LiveItemSql(db, "i", year, month) + " AND c.Inactive='N'", "",
                    " AND i.ItemKey IN (" + string.Join(",", missing.ToArray()) + ") " + ScpInvoiceRun.InterBillExclusion(db), expiry, out ignored);
                HashSet<long> counted = new HashSet<long>();
                foreach (DataRow r in due.Rows)
                {
                    long ck = KeyOfRow(r);
                    Gap g;
                    if (ck <= 0 || !byKey.TryGetValue(ck, out g)) continue;
                    if (S(r["InvoicedDocNo"]).Trim().Length > 0) continue;
                    if (r["IsWaive"] != DBNull.Value && Convert.ToBoolean(r["IsWaive"])) continue;
                    if (!counted.Add(D64(r["ItemKey"]))) continue;
                    g.NotLoaded.Add(S(r["ServiceItemNo"]));
                }
            }
            foreach (Gap g in byKey.Values) if (g.Machines > 0) gaps.Add(g);
            return gaps;
        }

        /// <summary>"PPD MERSING has 3 more machines not selected — include them?"</summary>
        public static string GapQuestion(List<Gap> gaps)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (Gap g in gaps)
            {
                sb.Append(g.Name).Append(" has ").Append(g.Machines).Append(g.Machines == 1 ? " more machine" : " more machines")
                  .Append(" not selected");
                if (g.NotLoaded.Count > 0)
                    sb.Append(" (").Append(g.NotLoaded.Count).Append(" of them not on this list: ")
                      .Append(string.Join(", ", g.NotLoaded.Count > 8 ? g.NotLoaded.GetRange(0, 8).ToArray() : g.NotLoaded.ToArray()))
                      .Append(g.NotLoaded.Count > 8 ? ", ..." : "").Append(")");
                sb.Append(".\r\n");
            }
            sb.Append("\r\nInclude them? A consolidation is one invoice; leaving them out bills them later on an invoice of their own.\r\n");
            sb.Append("Yes = include, No = generate without them, Cancel = stop.");
            return sb.ToString();
        }

        /// <summary>Tick the left-out rows that are loaded. Returns how many machines could not be
        /// ticked because they are not on the list.</summary>
        public static int TickGaps(List<Gap> gaps)
        {
            int missing = 0;
            foreach (Gap g in gaps)
            {
                foreach (DataRow r in g.Unticked)
                {
                    r["Sel"] = true;
                    if (r.Table.Columns.Contains("SelCssi")) r["SelCssi"] = true;
                }
                missing += g.NotLoaded.Count;
            }
            return missing;
        }

        // ───────────────────────────── history ─────────────────────────────

        /// <summary>SQL for the consolidation name on an invoice (Billing History): the invoice went to
        /// the consolidation's customer as its rental invoice, and the meter is a member machine's.
        /// Aliases: iv = dbo.IV, i = dbo.zSCP2_Item.</summary>
        public const string HistoryNameSql =
            "(SELECT TOP 1 rc.ConsolName FROM dbo.zSCP2_RentalConsolItem rci " +
            " JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = rci.ConsolKey " +
            " WHERE rci.ItemKey = i.ItemKey AND rc.DebtorCode = iv.DebtorCode AND iv.Description = N'Rental- [' + rc.ConsolName + N']')";

        private static string S(object o) { return o == null || o == DBNull.Value ? "" : o.ToString(); }
        private static long D64(object o) { long l; return o != null && o != DBNull.Value && long.TryParse(o.ToString(), out l) ? l : 0L; }
    }
}
