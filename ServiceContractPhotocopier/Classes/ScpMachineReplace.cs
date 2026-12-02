using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;
using AutoCount.Data;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>One replacement: the machine that left the contract and the one that took its place.</summary>
    public sealed class MachineReplaceLink
    {
        public long OldItemKey;
        public long NewItemKey;
        public long OldContractKey;
        public long NewContractKey;
        public string OldNo = "";
        public string NewNo = "";
        public string OldSerial = "";
        public string NewSerial = "";
        public DateTime ReplacedDate;
        /// <summary>yyyymm of the new machine's first billing period (zSCP2_Item.ReplaceFromPeriod).</summary>
        public int FirstPeriod;

        /// <summary>yyyymm of the old machine's last billing period (the one before the new machine's first).</summary>
        public int LastOldPeriod { get { return ScpMachineReplace.PeriodAdd(FirstNewPeriod, -1); } }

        /// <summary>yyyymm of the new machine's first billing period.</summary>
        public int FirstNewPeriod
        {
            get { return FirstPeriod > 0 ? FirstPeriod : ScpMachineReplace.PeriodAdd(ReplacedDate.Year * 100 + ReplacedDate.Month, 1); }
        }
    }

    /// <summary>One meter of the old machine, and what the new machine gets in its place.</summary>
    public sealed class ReplaceMeterLine
    {
        public long OldItemMeterKey;
        public string MeterTypeCode = "";
        public string MeterTypeName = "";
        public string MeterRole = "";
        public string Description = "";
        public string MachineSerialNo = "";
        public decimal Rate;
        public decimal MinCharges;
        public decimal Foc;
        public decimal RebatePct;
        public string Ladder = "";
        public bool HasCustomTiers;
        public bool IsFlat;
        public bool IsRental;
        public bool IsWaive;
        /// <summary>A counter that is read (BK / CL / any non-flat meter): the new machine starts it from its own reading.</summary>
        public bool IsRead;
        public DateTime? RentalStart;      // as stored (NULL = the machine's / contract's start)
        public DateTime? EffRentalStart;   // the start the invoice counts n/N from
        public int RentalMonths;           // as stored (0 = the term)
        public int EffRentalMonths;        // the N the invoice prints
        public decimal LastReading;        // the old machine's latest reading of this counter (else its initial reading)
        public DateTime? LastReadingDate;
        public int OpenWaives;             // open waive entries on the old meter
        /// <summary>What the user enters: the NEW machine's own reading of this counter on the replace date.</summary>
        public decimal NewInitialReading;
    }

    /// <summary>
    /// The old machine as it is now (Load), and what the user gives (the replace date and the new machine).
    /// </summary>
    public sealed class ReplaceRequest
    {
        // ---- the contract and the old machine, as loaded ----
        public long ContractKey;
        public string ContractNo = "";
        public string DebtorCode = "";
        public string DebtorName = "";
        public bool ContractInactive;
        public DateTime? ContractStart;
        public char RentalBasis = 'A';
        public long OldItemKey;
        public string OldServiceItemNo = "";
        public string OldSerial = "";
        public string OldItemCode = "";
        public string OldDescription = "";
        public string OldRefNo = "";
        public string OldDepartment = "";
        public bool OldInactive;
        public bool OldIsGroup;
        public bool OldMultiMachine;
        public DateTime? OldEffStart;
        public DateTime? OldEffExpiry;
        /// <summary>yyyymm of the old machine's last invoiced period (0 = never billed by the plug-in) and its invoice.</summary>
        public int OldLastBilledPeriod;
        public string OldLastBilledDocNo = "";
        public long OldReplacedBy;          // > 0: already replaced (by this ItemKey)
        /// <summary>When the old machine itself replaced another one: its own replace date and its first billing period.</summary>
        public DateTime? OldReplacedDate;
        public int OldFirstPeriod;
        /// <summary>The old machine's billing day (its own, else the contract's): decides which period is its last.</summary>
        public int OldBillingDay;
        /// <summary>Its contract (or the machine) is billed through Inter-Billing from another book.</summary>
        public bool InterBilled;
        /// <summary>Machine-scoped strategy rules of the contract that name the old machine ("RuleKind #key").</summary>
        public List<string> ScopedRules = new List<string>();
        public long ConsolKey;              // the Rental Consolidation the old machine is in (0 = none)
        public string ConsolName = "";
        public List<ReplaceMeterLine> Meters = new List<ReplaceMeterLine>();

        // ---- what the user gives ----
        public DateTime? ReplaceDate;
        /// <summary>&gt; 0 = an existing machine that has no contract; 0 = a new machine is created.</summary>
        public long NewItemKey;
        /// <summary>A new machine's CSSI number; blank = the next number (Service Item numbering).</summary>
        public string NewServiceItemNo = "";
        public string NewSerial = "";
        /// <summary>A new machine's model (AutoCount item); blank = the old machine's.</summary>
        public string NewItemCode = "";
        public string NewDescription = "";
        /// <summary>The new machine's Ref No; blank = the old machine's (the agreement it continues).</summary>
        public string NewRefNo = "";
        public string Remark = "";
        /// <summary>Who does it (audit); null = the logged-in AutoCount user. A tool says who it is.</summary>
        public string User;
    }

    public sealed class ReplaceCheckResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>What will happen, in the order it happens (shown before the user confirms).</summary>
        public readonly List<string> Plan = new List<string>();
        public bool Ok { get { return Errors.Count == 0; } }

        public string Text()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string e in Errors) sb.Append("NOT POSSIBLE: ").Append(e).Append("\r\n");
            foreach (string p in Plan) sb.Append(p).Append("\r\n");
            foreach (string w in Warnings) sb.Append("Note: ").Append(w).Append("\r\n");
            return sb.ToString().TrimEnd();
        }
    }

    public sealed class ReplaceResult
    {
        public long NewItemKey;
        public string NewServiceItemNo = "";
        public Guid ChangeSet;
        public readonly List<string> Done = new List<string>();
    }

    /// <summary>
    /// A machine of the past (phase 3 of the V8 migration): a swap Master Accounting already made, recorded with
    /// the old machine created INACTIVE inside the contract of the machine that replaced it.
    /// </summary>
    public sealed class ReplacePastRequest
    {
        public long ContractKey;
        public long NewItemKey;             // the machine that replaced it (already in the contract)
        public DateTime ReplaceDate;
        public string OldServiceItemNo = "";
        public string OldSerial = "";
        public string OldItemCode = "";
        public string OldDescription = "";
        public string OldRefNo = "";
        public string OldDepartment = "";
        public DateTime? OldStart;
        public DateTime? OldExpiry;
        public string Remark = "";
        public string User;
        public List<ReplacePastMeter> Meters = new List<ReplacePastMeter>();
    }

    public sealed class ReplacePastMeter
    {
        public string MeterTypeCode = "";
        public string MeterRole = "";
        public string Description = "";
        public decimal Rate;
        public decimal MinCharges;
        public decimal Foc;
        public decimal RebatePct;
        public string Ladder = "";
        public decimal InitialReading;
        public DateTime? RentalStart;
        public int RentalMonths;
        public char RentalBasis = 'A';
        /// <summary>The last reading the old system billed (kept as the meter's reading on that date); null = none.</summary>
        public decimal? LastReading;
        public DateTime? LastReadingDate;
        public string LastReadingRemark = "";
    }

    /// <summary>
    /// Replace Machine (27/11/2026): a machine swapped for another one STAYS in the contract.
    ///
    /// <para>Until now swapping a machine detached the old one (zSCP2_Contract_Form sets ContractKey = NULL), so
    /// it vanished from the contract with its readings, invoices and Billing History. Now the old machine stays,
    /// inactive from the replace date ("Replaced by CSSI xxx"); the new one goes right below it with the link
    /// (zSCP2_Item.ReplacesItemKey + ReplacedDate) and gets the old one's terms: the rental meter (type, price,
    /// RentalStartDate, N, basis) so n/N carries on (34/36 -> 35/36), the line label, bill / merge groups, the DO /
    /// branch fields, the Rental Consolidation membership (same line text and position), and the BK / CL meters'
    /// structure and rates (rate, FOC, rebate, ladder, own tiers; the divisor is the meter type's) -- with the NEW
    /// machine's own initial readings.</para>
    ///
    /// <para>Billing (the one rule, <see cref="WindowSql"/> + <see cref="LiveItemSql"/>, used by ScpBillingRows.Load
    /// and every screen's inactive filter): the old machine bills every period before the new machine's first
    /// (zSCP2_Item.ReplaceFromPeriod, <see cref="FirstNewPeriod"/>): its final copies and that period's rental go on the
    /// replace month's invoice when the date is on or before its billing day, else on the next month's (that month's
    /// invoice went out before the swap); the new one bills from the period after. So June 2026 was still CSSI
    /// 00001292 at 34/36 and July CSSI 00003208 at 35/36 (19/6, billing day 28), as Master Accounting billed it, and a
    /// rental is never charged twice. The new machine's first rental in advance is one month when its predecessor's
    /// rental paid it (ScpBillingRows.ApplyRentalBasis, IsReplacement / <see cref="ReplacementsPaidBefore"/>).</para>
    ///
    /// <para>History stays where it happened: the old machine keeps its meters, readings, period stamps and
    /// invoices; nothing is moved.</para>
    /// </summary>
    public static class ScpMachineReplace
    {
        public const string REASON_PREFIX = "Replaced by ";
        public const string SOURCE = "REPLACE";

        // ───────────────────────────── schema + rights ─────────────────────────────

        private static readonly Dictionary<string, bool> _hasColumns = new Dictionary<string, bool>();

        /// <summary>Does this book have the v15 columns (the plug-in's migrations add them)? Remembered once true.</summary>
        public static bool HasColumns(DBSetting db)
        {
            if (db == null) return false;
            string k = db.ConnectionString ?? "";
            lock (_hasColumns)
            {
                bool known;
                if (_hasColumns.TryGetValue(k, out known) && known) return true;
            }
            bool has = false;
            try
            {
                object o = db.ExecuteScalar(
                    "SELECT CASE WHEN COL_LENGTH('dbo.zSCP2_Item','ReplacesItemKey') IS NULL OR COL_LENGTH('dbo.zSCP2_Item','ReplacedDate') IS NULL " +
                    "OR COL_LENGTH('dbo.zSCP2_Item','InactiveDate') IS NULL OR COL_LENGTH('dbo.zSCP2_Item','InactiveReason') IS NULL " +
                    "OR COL_LENGTH('dbo.zSCP2_Item','ReplaceFromPeriod') IS NULL THEN 0 ELSE 1 END");
                has = o != null && o != DBNull.Value && Convert.ToInt32(o) == 1;
            }
            catch { has = false; }
            lock (_hasColumns) _hasColumns[k] = has;
            return has;
        }

        /// <summary>The REPLACE MACHINE right.</summary>
        public static bool CanReplaceRight()
        {
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                return s != null && s.AccessRight != null && s.AccessRight.IsAccessible(AccessRightsConsts.CMD_SCP_REPLACE_MACHINE);
            }
            catch { return false; }
        }

        // ───────────────────────────── the billing rule (SQL) ─────────────────────────────

        /// <summary>yyyymm of the replacing machine's first billing period: the month after the replace date's month when
        /// the date is on or before the old machine's billing day (that month's invoice still carries its final reading),
        /// else one month later (that month's invoice went out before the swap, so the final copies go on the next one).
        /// 19/6/2026 with billing day 28 -> 202607; 19/6/2026 with billing day 1 -> 202608.</summary>
        public static int FirstNewPeriod(DateTime replaceDate, int billingDay)
        {
            int monthEnd = DateTime.DaysInMonth(replaceDate.Year, replaceDate.Month);
            int day = billingDay < 1 || billingDay > monthEnd ? monthEnd : billingDay;
            return PeriodAdd(Period(replaceDate), replaceDate.Day <= day ? 1 : 2);
        }

        /// <summary>The stored first period of a replacing machine <paramref name="a"/> (with the plain month-after rule as a fallback).</summary>
        private static string FromSql(string a)
        {
            return "ISNULL(" + a + ".ReplaceFromPeriod, YEAR(DATEADD(MONTH, 1, " + a + ".ReplacedDate)) * 100 + MONTH(DATEADD(MONTH, 1, " + a + ".ReplacedDate)))";
        }

        private static string P(int year, int month) { return (year * 100 + month).ToString(CultureInfo.InvariantCulture); }

        /// <summary>
        /// Machine <paramref name="a"/> is live for billing period year/month: active, or replaced (by a machine in the same
        /// contract) whose replacement starts billing after that period -- the period is the replaced machine's last (or an
        /// earlier one), and it still bills its final copies and that period's rental. Use it where a screen filters "i.Inactive='N'".
        /// </summary>
        public static string LiveItemSql(DBSetting db, string a, int year, int month)
        {
            return LiveItemSqlAt(db, a, P(year, month));
        }

        /// <summary>The same for a period given as an SQL yyyymm expression (e.g. "e.PeriodYear * 100 + e.PeriodMonth").</summary>
        public static string LiveItemSqlAt(DBSetting db, string a, string periodExpr)
        {
            if (!HasColumns(db)) return "ISNULL(" + a + ".Inactive,'N') = 'N'";
            return "(ISNULL(" + a + ".Inactive,'N') = 'N' OR EXISTS (SELECT 1 FROM dbo.zSCP2_Item rpl WHERE rpl.ReplacesItemKey = " + a + ".ItemKey " +
                   "AND rpl.ContractKey = " + a + ".ContractKey AND " + FromSql("rpl") + " > (" + periodExpr + ")))";
        }

        /// <summary>
        /// The replacement window, ANDed into every billing load whatever its inactive filter: a replacing machine is not
        /// billed before its first period, and a replaced machine not from that period on while the two are in the same
        /// contract -- even if somebody makes it active again. Never doubles a machine.
        /// </summary>
        public static string WindowSql(DBSetting db, string a, int year, int month)
        {
            return WindowSqlAt(db, a, P(year, month));
        }

        /// <summary>The same for a period given as an SQL yyyymm expression.</summary>
        public static string WindowSqlAt(DBSetting db, string a, string periodExpr)
        {
            if (!HasColumns(db)) return "1=1";
            return "((" + a + ".ReplacesItemKey IS NULL OR " + FromSql(a) + " <= (" + periodExpr + ")) " +
                   "AND NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item rpo WHERE rpo.ReplacesItemKey = " + a + ".ItemKey " +
                   "AND rpo.ContractKey = " + a + ".ContractKey AND " + FromSql("rpo") + " <= (" + periodExpr + ")))";
        }

        /// <summary>Machine <paramref name="a"/> has not been replaced (by a machine in the same contract). The PUMS auto-fetch
        /// uses it: a replaced machine's final reading is the one taken at the swap, keyed by a person -- a later PUMS value
        /// (the machine at the warehouse or its next customer) must not overwrite and lock it.</summary>
        public static string NotReplacedSql(DBSetting db, string a)
        {
            if (!HasColumns(db)) return "1=1";
            return "NOT EXISTS (SELECT 1 FROM dbo.zSCP2_Item rpf WHERE rpf.ReplacesItemKey = " + a + ".ItemKey AND rpf.ContractKey = " + a + ".ContractKey)";
        }

        /// <summary>
        /// The replacing machines (same contract as the machine they replaced) whose predecessor's RENTAL was invoiced for
        /// the period before year/month. In advance, that invoice paid this period's rental, so the replacing machine did
        /// not "join late": ScpBillingRows.ApplyRentalBasis bills it one month, never the two-month catch-up. When the
        /// predecessor's rental of that period was not invoiced (its last month in advance, a swap recorded before the
        /// plug-in billed it, or a link to another contract) the usual rule applies.
        /// </summary>
        public static HashSet<long> ReplacementsPaidBefore(DBSetting db, int year, int month)
        {
            HashSet<long> set = new HashSet<long>();
            if (!HasColumns(db)) return set;
            int prev = PeriodAdd(year * 100 + month, -1);
            foreach (DataRow r in db.GetDataTable(
                "SELECT n.ItemKey FROM dbo.zSCP2_Item n JOIN dbo.zSCP2_Item o ON o.ItemKey = n.ReplacesItemKey AND o.ContractKey = n.ContractKey " +
                "WHERE n.ReplacesItemKey IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                "  WHERE m.ItemKey = o.ItemKey AND " + ScpStrategy.RentalRoleSql("m") + " AND e.PeriodYear * 100 + e.PeriodMonth = " + prev +
                "    AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> ''))", false).Rows)
                set.Add(Convert.ToInt64(r["ItemKey"]));
            return set;
        }

        /// <summary>The machines among <paramref name="itemKeys"/> that replaced another one.</summary>
        public static HashSet<long> Replacements(DBSetting db, IEnumerable<long> itemKeys)
        {
            HashSet<long> set = new HashSet<long>();
            if (!HasColumns(db) || itemKeys == null) return set;
            List<string> ks = Keys(itemKeys);
            if (ks.Count == 0) return set;
            for (int i = 0; i < ks.Count; i += 500)
            {
                DataTable t = db.GetDataTable("SELECT ItemKey FROM dbo.zSCP2_Item WHERE ReplacesItemKey IS NOT NULL AND ItemKey IN (" +
                                              string.Join(",", ks.GetRange(i, Math.Min(500, ks.Count - i)).ToArray()) + ")", false);
                foreach (DataRow r in t.Rows) set.Add(Convert.ToInt64(r["ItemKey"]));
            }
            return set;
        }

        /// <summary>The machines these machines replaced in the same contract, as old ItemKey -> new ItemKey (one level).</summary>
        public static Dictionary<long, long> PredecessorsOf(DBSetting db, IEnumerable<long> newItemKeys)
        {
            Dictionary<long, long> map = new Dictionary<long, long>();
            if (!HasColumns(db) || newItemKeys == null) return map;
            List<string> ks = Keys(newItemKeys);
            for (int i = 0; i < ks.Count; i += 500)
            {
                DataTable t = db.GetDataTable("SELECT n.ItemKey, n.ReplacesItemKey FROM dbo.zSCP2_Item n JOIN dbo.zSCP2_Item o ON o.ItemKey = n.ReplacesItemKey " +
                                              "AND o.ContractKey = n.ContractKey WHERE n.ItemKey IN (" +
                                              string.Join(",", ks.GetRange(i, Math.Min(500, ks.Count - i)).ToArray()) + ")", false);
                foreach (DataRow r in t.Rows) map[Convert.ToInt64(r["ReplacesItemKey"])] = Convert.ToInt64(r["ItemKey"]);
            }
            return map;
        }

        /// <summary>Every replacement where either machine is in the contract (0 = every replacement in the book).</summary>
        public static List<MachineReplaceLink> Links(DBSetting db, long contractKey)
        {
            List<MachineReplaceLink> list = new List<MachineReplaceLink>();
            if (!HasColumns(db)) return list;
            DataTable t = db.GetDataTable(
                "SELECT n.ItemKey AS NewKey, n.ServiceItemNo AS NewNo, ISNULL(n.SerialNumber,'') AS NewSerial, n.ContractKey AS NewContract, " +
                "       n.ReplacedDate, n.ReplaceFromPeriod, o.ItemKey AS OldKey, ISNULL(o.ServiceItemNo,'') AS OldNo, ISNULL(o.SerialNumber,'') AS OldSerial, " +
                "       o.ContractKey AS OldContract " +
                "FROM dbo.zSCP2_Item n LEFT JOIN dbo.zSCP2_Item o ON o.ItemKey = n.ReplacesItemKey " +
                "WHERE n.ReplacesItemKey IS NOT NULL" +
                (contractKey > 0 ? " AND (n.ContractKey = " + contractKey + " OR o.ContractKey = " + contractKey + ")" : "") +
                " ORDER BY n.ReplacedDate, n.ItemKey", false);
            foreach (DataRow r in t.Rows)
            {
                MachineReplaceLink l = new MachineReplaceLink();
                l.NewItemKey = Convert.ToInt64(r["NewKey"]);
                l.NewNo = S(r["NewNo"]);
                l.NewSerial = S(r["NewSerial"]);
                l.NewContractKey = r["NewContract"] == DBNull.Value ? 0L : Convert.ToInt64(r["NewContract"]);
                l.OldItemKey = r["OldKey"] == DBNull.Value ? 0L : Convert.ToInt64(r["OldKey"]);
                l.OldNo = S(r["OldNo"]);
                l.OldSerial = S(r["OldSerial"]);
                l.OldContractKey = r["OldContract"] == DBNull.Value ? 0L : Convert.ToInt64(r["OldContract"]);
                l.ReplacedDate = r["ReplacedDate"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(r["ReplacedDate"]).Date;
                l.FirstPeriod = r["ReplaceFromPeriod"] == DBNull.Value ? 0 : Convert.ToInt32(r["ReplaceFromPeriod"]);
                list.Add(l);
            }
            return list;
        }

        /// <summary>The grid's words for the old machine: "Replaced by CSSI 00003208 on 19/06/2026".</summary>
        public static string OldText(MachineReplaceLink l)
        {
            return REASON_PREFIX + (l.NewNo.Length > 0 ? l.NewNo : "machine " + l.NewItemKey) + " on " + D(l.ReplacedDate);
        }

        /// <summary>The grid's words for the new machine: "Replaces CSSI 00001292 (19/06/2026)".</summary>
        public static string NewText(MachineReplaceLink l)
        {
            return "Replaces " + (l.OldNo.Length > 0 ? l.OldNo : "machine " + l.OldItemKey) + " (" + D(l.ReplacedDate) + ")";
        }

        /// <summary>The machines a new one can be, that already exist: active, not the group machine, with no contract.</summary>
        public static DataTable ContractlessMachines(DBSetting db)
        {
            return db.GetDataTable(
                "SELECT i.ItemKey, i.ServiceItemNo, ISNULL(i.SerialNumber,'') AS SerialNumber, ISNULL(i.ItemCode,'') AS ItemCode, " +
                "       ISNULL(i.Description,'') AS Description, ISNULL(i.OwnerDebtorCode,'') AS OwnerDebtorCode " +
                "FROM dbo.zSCP2_Item i WHERE i.ContractKey IS NULL AND ISNULL(i.Inactive,'N') = 'N' AND ISNULL(i.IsGroupItem,'N') = 'N'" +
                (HasColumns(db) ? " AND i.ReplacesItemKey IS NULL" : "") +
                " ORDER BY i.ServiceItemNo", false);
        }

        // ───────────────────────────── load ─────────────────────────────

        /// <summary>The contract, the old machine and its meters as they are now. Null when the machine is not in the contract.</summary>
        public static ReplaceRequest Load(DBSetting db, long contractKey, long oldItemKey)
        {
            DataTable c = db.GetDataTable(
                "SELECT c.ContractKey, c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, ISNULL(c.Inactive,'N') AS Inactive, " +
                "       c.ServiceStartDate, ISNULL(c.RentalBasis,'A') AS RentalBasis, ISNULL(c.BillingDay,0) AS BillingDay " +
                "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode WHERE c.ContractKey = " + contractKey, false);
            if (c.Rows.Count == 0) return null;
            DataTable it = db.GetDataTable(
                "SELECT i.*, COALESCE(i.ServiceStartDate, c.ServiceStartDate) AS EffStart, COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) AS EffExpiry " +
                "FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "WHERE i.ItemKey = " + oldItemKey + " AND i.ContractKey = " + contractKey, false);
            if (it.Rows.Count == 0) return null;
            DataRow h = c.Rows[0], o = it.Rows[0];
            ReplaceRequest q = new ReplaceRequest();
            q.ContractKey = contractKey;
            q.ContractNo = S(h["ContractNo"]);
            q.DebtorCode = S(h["DebtorCode"]);
            q.DebtorName = S(h["DebtorName"]);
            q.ContractInactive = S(h["Inactive"]) == "Y";
            q.ContractStart = Dt(h["ServiceStartDate"]);
            q.RentalBasis = S(h["RentalBasis"]).Trim().ToUpperInvariant() == "P" ? 'P' : 'A';
            q.OldItemKey = oldItemKey;
            q.OldServiceItemNo = S(o["ServiceItemNo"]);
            q.OldSerial = S(o["SerialNumber"]).Trim();
            q.OldItemCode = S(o["ItemCode"]);
            q.OldDescription = S(o["Description"]);
            q.OldRefNo = Col(o, "ReferenceNo");
            q.OldDepartment = S(o["DepartmentCode"]);
            q.OldInactive = S(o["Inactive"]) == "Y";
            q.OldIsGroup = Col(o, "IsGroupItem") == "Y";
            q.OldMultiMachine = Col(o, "MultiMachine") == "Y";
            q.OldEffStart = Dt(o["EffStart"]);
            q.OldEffExpiry = Dt(o["EffExpiry"]);
            q.OldBillingDay = o["BillingDayOverride"] != DBNull.Value ? Int(o["BillingDayOverride"]) : Int(h["BillingDay"]);
            if (HasColumns(db))
            {
                object by = db.ExecuteScalar("SELECT TOP 1 ItemKey FROM dbo.zSCP2_Item WHERE ReplacesItemKey = " + oldItemKey);
                q.OldReplacedBy = by == null || by == DBNull.Value ? 0L : Convert.ToInt64(by);
                if (o["ReplacesItemKey"] != DBNull.Value)
                {
                    q.OldReplacedDate = Dt(o["ReplacedDate"]);
                    q.OldFirstPeriod = o["ReplaceFromPeriod"] != DBNull.Value ? Int(o["ReplaceFromPeriod"])
                        : (q.OldReplacedDate.HasValue ? PeriodAdd(Period(q.OldReplacedDate.Value), 1) : 0);
                }
            }
            LastBilled(db, oldItemKey, out q.OldLastBilledPeriod, out q.OldLastBilledDocNo);
            try
            {
                q.InterBilled = ScpInterBillGuard.ContractIsSourced(db, contractKey) || ScpInterBillGuard.ItemIsSourced(db, oldItemKey);
            }
            catch { q.InterBilled = false; }   // a book without the Inter-Billing tables
            // strategy rules of the contract that name this machine (their key sets get the new machine too)
            foreach (DataRow r in db.GetDataTable("SELECT ContractRuleKey, ISNULL(RuleKind,'') AS RuleKind, ISNULL(ServiceItemKeys,'') AS Keys " +
                                                  "FROM dbo.zSCP2_ContractStrategyRule WHERE ContractKey = " + contractKey, false).Rows)
            {
                List<long> keys = new List<long>();
                ScpStrategy.ParseItemKeys(S(r["Keys"]), keys);
                if (keys.Contains(oldItemKey)) q.ScopedRules.Add(S(r["RuleKind"]) + " #" + S(r["ContractRuleKey"]));
            }
            if (ScpRentalConsol.TablesExist(db))
            {
                DataTable rc = db.GetDataTable("SELECT rc.ConsolKey, ISNULL(rc.ConsolName,'') AS ConsolName, rc.ConsolCode FROM dbo.zSCP2_RentalConsolItem ci " +
                                               "JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey WHERE ci.ItemKey = " + oldItemKey, false);
                if (rc.Rows.Count > 0)
                {
                    q.ConsolKey = Convert.ToInt64(rc.Rows[0]["ConsolKey"]);
                    q.ConsolName = S(rc.Rows[0]["ConsolName"]).Trim().Length > 0 ? S(rc.Rows[0]["ConsolName"]).Trim() : S(rc.Rows[0]["ConsolCode"]).Trim();
                }
            }

            DataTable m = db.GetDataTable(
                "SELECT m.*, ISNULL(mt.Description,'') AS TypeName, ISNULL(mt.IsFlatCharge,'N') AS IsFlatCharge, ISNULL(mt.IsRentalWaive,'N') AS IsRentalWaive, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeterPrice p WHERE p.ItemMeterKey = m.ItemMeterKey) AS Tiers, " +
                "  lr.MeterTransReading AS LastReading, lr.MeterTransDate AS LastDate " +
                "FROM dbo.zSCP2_ItemMeter m LEFT JOIN dbo.zSCP_MeterType mt ON mt.MeterTypeCode = m.MeterTypeCode " +
                "OUTER APPLY (SELECT TOP 1 t.MeterTransReading, t.MeterTransDate FROM dbo.zSCP_MeterTrans t WHERE t.ServiceItemMeterTypeKey = m.ItemMeterKey " +
                "             ORDER BY t.MeterTransDate DESC, t.MeterTransKey DESC) lr " +
                "WHERE m.ItemKey = " + oldItemKey + " ORDER BY m.ItemMeterKey", false);
            Dictionary<long, int> waives = OpenWaives(db, oldItemKey);
            foreach (DataRow r in m.Rows)
            {
                ReplaceMeterLine x = new ReplaceMeterLine();
                x.OldItemMeterKey = Convert.ToInt64(r["ItemMeterKey"]);
                x.MeterTypeCode = S(r["MeterTypeCode"]);
                x.MeterTypeName = S(r["TypeName"]);
                x.MeterRole = S(r["MeterRole"]).Trim().ToUpperInvariant();
                x.Description = Col(r, "Description");
                x.MachineSerialNo = Col(r, "MachineSerialNo").Trim();
                x.Rate = Dec(r["ChargesRate"]);
                x.MinCharges = Dec(r["MinimumCharges"]);
                x.Foc = Dec(r["FOCQty"]);
                x.RebatePct = Dec(r["RebateQtyInPercent"]);
                x.Ladder = S(r["MeterMultiPriceCode"]);
                x.HasCustomTiers = Int(r["Tiers"]) > 0;
                bool typeFlat = S(r["IsFlatCharge"]) == "Y", typeWaive = S(r["IsRentalWaive"]) == "Y";
                x.IsFlat = typeFlat || typeWaive;
                x.IsWaive = ScpStrategy.IsWaiveRole(x.MeterRole, typeWaive);
                x.IsRental = ScpContractRenewal.IsRentalMeter(x.MeterRole, x.MeterTypeCode, typeFlat, typeWaive, x.MinCharges);
                x.IsRead = !x.IsFlat;
                x.RentalStart = r.Table.Columns.Contains("RentalStartDate") ? Dt(r["RentalStartDate"]) : null;
                x.RentalMonths = r.Table.Columns.Contains("RentalMonths") ? Int(r["RentalMonths"]) : 0;
                x.EffRentalStart = x.RentalStart ?? q.OldEffStart;
                x.EffRentalMonths = x.RentalMonths > 0 ? x.RentalMonths
                    : ScpStrategy.TermMonths(q.OldEffStart.HasValue ? (object)q.OldEffStart.Value : DBNull.Value,
                                             q.OldEffExpiry.HasValue ? (object)q.OldEffExpiry.Value : DBNull.Value);
                x.LastReading = r["LastReading"] == DBNull.Value ? Dec(r["InitialReading"]) : Dec(r["LastReading"]);
                x.LastReadingDate = Dt(r["LastDate"]);
                int ow;
                x.OpenWaives = waives.TryGetValue(x.OldItemMeterKey, out ow) ? ow : 0;
                q.Meters.Add(x);
            }
            return q;
        }

        /// <summary>yyyymm of a machine's last invoiced period (any of its meters; 0 = never) and that invoice.</summary>
        public static int LastBilledPeriod(DBSetting db, long itemKey, out string docNo)
        {
            int p;
            LastBilled(db, itemKey, false, out p, out docNo);
            return p;
        }

        /// <summary>The same over the machine's RENTAL meters only -- what its rental is paid up to (Renew's overlap rule).</summary>
        public static int LastRentalBilledPeriod(DBSetting db, long itemKey, out string docNo)
        {
            int p;
            LastBilled(db, itemKey, true, out p, out docNo);
            return p;
        }

        private static void LastBilled(DBSetting db, long itemKey, out int period, out string docNo)
        {
            LastBilled(db, itemKey, false, out period, out docNo);
        }

        private static void LastBilled(DBSetting db, long itemKey, bool rentalOnly, out int period, out string docNo)
        {
            period = 0; docNo = "";
            DataTable t = db.GetDataTable(
                "SELECT TOP 1 e.PeriodYear * 100 + e.PeriodMonth AS P, ISNULL(e.InvoicedDocNo,'') AS DocNo FROM dbo.zSCP2_MeterEntry e " +
                "JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = " + itemKey +
                (rentalOnly ? " AND " + ScpStrategy.RentalRoleSql("m") : "") +
                " AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '') ORDER BY e.PeriodYear DESC, e.PeriodMonth DESC", false);
            if (t.Rows.Count == 0) return;
            period = Int(t.Rows[0]["P"]);
            docNo = S(t.Rows[0]["DocNo"]);
        }

        private static Dictionary<long, int> OpenWaives(DBSetting db, long itemKey)
        {
            Dictionary<long, int> d = new Dictionary<long, int>();
            try
            {
                if (Int(db.ExecuteScalar("SELECT CASE WHEN OBJECT_ID('dbo.zSCP2_MeterWaive','U') IS NULL THEN 0 ELSE 1 END")) == 0) return d;
                DataTable t = db.GetDataTable(
                    "SELECT w.ItemMeterKey, COUNT(*) AS N FROM dbo.zSCP2_MeterWaive w JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = w.ItemMeterKey " +
                    "WHERE m.ItemKey = " + itemKey + " AND ISNULL(w.Cancelled,'N') <> 'Y' AND w.InvoicedAt IS NULL GROUP BY w.ItemMeterKey", false);
                foreach (DataRow r in t.Rows) d[Convert.ToInt64(r["ItemMeterKey"])] = Int(r["N"]);
            }
            catch { }
            return d;
        }

        // ───────────────────────────── check ─────────────────────────────

        /// <summary>What is wrong with the request (Errors: it cannot be done), what to know (Warnings), and what
        /// will happen (Plan). Reads the book; writes nothing.</summary>
        public static ReplaceCheckResult Check(DBSetting db, ReplaceRequest q)
        {
            ReplaceCheckResult ck = new ReplaceCheckResult();
            if (q == null) { ck.Errors.Add("Nothing to replace."); return ck; }
            if (!HasColumns(db)) { ck.Errors.Add("This book does not have the Replace Machine columns yet (log in again so the plug-in updates the book)."); return ck; }
            string oldNo = q.OldServiceItemNo;
            if (q.ContractInactive) ck.Errors.Add("Contract " + q.ContractNo + " is inactive -- make it active before replacing a machine.");
            if (q.OldInactive) ck.Errors.Add(oldNo + " is already inactive -- only an active machine can be replaced.");
            if (q.OldIsGroup) ck.Errors.Add(oldNo + " is the contract's group machine, not a machine.");
            if (q.OldMultiMachine) ck.Errors.Add(oldNo + " is a multi-machine CSSI -- replace the unit on its meters instead.");
            if (q.OldReplacedBy > 0) ck.Errors.Add(oldNo + " has already been replaced.");
            if (q.InterBilled) ck.Errors.Add("Contract " + q.ContractNo + " is billed through Inter-Billing from another book -- replace the machine in that book.");

            // ---- the date: the old machine's last billing period and the new one's first ----
            if (!q.ReplaceDate.HasValue) ck.Errors.Add("Enter the replace date.");
            int month = 0, next = 0;
            if (q.ReplaceDate.HasValue)
            {
                DateTime d = q.ReplaceDate.Value.Date;
                next = FirstNewPeriod(d, q.OldBillingDay);
                month = PeriodAdd(next, -1);
                if (q.OldEffStart.HasValue && d < q.OldEffStart.Value)
                    ck.Errors.Add("The replace date " + D(d) + " is before " + oldNo + " started (" + D(q.OldEffStart) + ").");
                if (q.OldFirstPeriod > 0 && month < q.OldFirstPeriod)
                    ck.Errors.Add(oldNo + " only took over on " + D(q.OldReplacedDate) + " and bills from " + MonthLabel(q.OldFirstPeriod) +
                                  ": replace it so that it bills at least that period (a later date).");
                if (q.OldLastBilledPeriod > month)
                    ck.Errors.Add(oldNo + " is already invoiced for " + MonthLabel(q.OldLastBilledPeriod) + " (" + q.OldLastBilledDocNo + "), after its last period " +
                                  MonthLabel(month) + " for this date -- pick a later replace date.");
                if (d > DateTime.Today.AddYears(1)) ck.Errors.Add("The replace date " + D(d) + " is more than a year ahead.");
                else if (d > DateTime.Today) ck.Warnings.Add("The replace date " + D(d) + " is in the future: the machines change over in the billing from " + MonthLabel(next) + ".");
                if (month != Period(d))
                    ck.Warnings.Add(D(d) + " is after " + oldNo + "'s billing day (" + q.OldBillingDay + "): its " + MonthLabel(Period(d)) + " invoice is billed before the swap, " +
                                    "so its final copies (and that period's rental) go on the " + MonthLabel(month) + " invoice; the new machine bills from " + MonthLabel(next) + ".");
                if (q.OldLastBilledPeriod == month && q.OldLastBilledDocNo.Length > 0)
                    ck.Warnings.Add(oldNo + "'s " + MonthLabel(month) + " invoice " + q.OldLastBilledDocNo + " is already made: copies after its reading up to the " +
                                    "replace date are not billed by either machine. Delete and make it again with the final reading, or bill them by hand.");
                try
                {
                    // a staged / locked reading of the last period dated BEFORE the swap leaves copies to nobody
                    object early = db.ExecuteScalar(
                        "SELECT TOP 1 CONVERT(varchar(10), e.ReadingDate, 103) + CASE WHEN e.LockedAt IS NOT NULL THEN ' (locked)' ELSE '' END FROM dbo.zSCP2_MeterEntry e " +
                        "JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = " + q.OldItemKey +
                        " AND e.PeriodYear * 100 + e.PeriodMonth = " + month + " AND e.ReadingDate < '" + d.ToString("yyyyMMdd") + "' AND ISNULL(e.InvoicedDocNo,'') = ''");
                    if (early != null && early != DBNull.Value)
                        ck.Warnings.Add(oldNo + "'s " + MonthLabel(month) + " reading is staged on " + Convert.ToString(early) + ", before the replace date: " +
                                        "replace it with the final reading of " + D(d) + " (or the copies in between are billed by nobody).");
                }
                catch { }
                if (q.OldEffExpiry.HasValue && d > q.OldEffExpiry.Value)
                    ck.Warnings.Add("The replace date is after " + oldNo + "'s expiry (" + D(q.OldEffExpiry) + "): the new machine gets the same expiry -- renew it if the deal goes on.");
            }

            // ---- the new machine ----
            string newSerial = (q.NewSerial ?? "").Trim();
            string newNo = (q.NewServiceItemNo ?? "").Trim();
            if (q.NewItemKey > 0)
            {
                DataTable n = db.GetDataTable("SELECT ServiceItemNo, ISNULL(SerialNumber,'') AS SerialNumber, ContractKey, ISNULL(Inactive,'N') AS Inactive, " +
                                              "ISNULL(IsGroupItem,'N') AS IsGroupItem, ReplacesItemKey, ISNULL(OwnerDebtorCode,'') AS OwnerDebtorCode " +
                                              "FROM dbo.zSCP2_Item WHERE ItemKey = " + q.NewItemKey, false);
                if (n.Rows.Count == 0) ck.Errors.Add("The machine picked no longer exists.");
                else
                {
                    DataRow r = n.Rows[0];
                    newNo = S(r["ServiceItemNo"]);
                    newSerial = S(r["SerialNumber"]).Trim();
                    if (r["ContractKey"] != DBNull.Value) ck.Errors.Add(newNo + " is in a contract -- detach it first, or pick a machine with no contract.");
                    if (S(r["Inactive"]) == "Y") ck.Errors.Add(newNo + " is inactive.");
                    if (S(r["IsGroupItem"]) == "Y") ck.Errors.Add(newNo + " is a group machine.");
                    if (r["ReplacesItemKey"] != DBNull.Value) ck.Errors.Add(newNo + " already replaced another machine.");
                    if (q.NewItemKey == q.OldItemKey) ck.Errors.Add("A machine cannot replace itself.");
                    string hist = HistoryOf(db, q.NewItemKey);
                    if (hist.Length > 0) ck.Errors.Add(newNo + " already has " + hist + " -- the new machine starts clean; pick a machine without history, or a new one.");
                    string owner = S(r["OwnerDebtorCode"]).Trim();
                    if (owner.Length > 0 && !string.Equals(owner, q.DebtorCode, StringComparison.OrdinalIgnoreCase))
                        ck.Warnings.Add(newNo + " is owned by " + owner + ": it becomes " + q.DebtorCode + "'s machine in this contract.");
                    if (ScpRentalConsol.TablesExist(db))
                    {
                        object rc = db.ExecuteScalar("SELECT TOP 1 rc.ConsolCode FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey " +
                                                     "WHERE ci.ItemKey = " + q.NewItemKey);
                        if (rc != null && rc != DBNull.Value)
                            ck.Errors.Add(newNo + " is still in Rental Consolidation " + Convert.ToString(rc) + " -- take it out there first.");
                    }
                }
            }
            else
            {
                if (newNo.Length > 50) ck.Errors.Add("The new CSSI number can be at most 50 characters.");
                else if (newNo.Length > 0 && Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_Item WHERE ServiceItemNo = ?", newNo)) > 0)
                    ck.Errors.Add(newNo + " already exists -- pick it as an existing machine, or use another number.");
                if ((q.NewItemCode ?? "").Trim().Length > 40) ck.Errors.Add("Item Code can be at most 40 characters.");
                else if ((q.NewItemCode ?? "").Trim().Length > 0 &&
                         Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo.Item WHERE ItemCode = ?", q.NewItemCode.Trim())) == 0)
                    ck.Errors.Add("Item Code " + q.NewItemCode.Trim() + " is not an item in this book.");
                else if ((q.NewItemCode ?? "").Trim().Length == 0 && q.OldItemCode.Length > 0)
                    ck.Warnings.Add("No Item Code given: the new machine keeps the old model " + q.OldItemCode + ".");
                if ((q.NewDescription ?? "").Length > 200) ck.Errors.Add("Description can be at most 200 characters.");
            }
            if (newSerial.Length == 0) ck.Errors.Add("The new machine needs its serial number -- PUMS readings are matched by serial.");
            else if (newSerial.Length > 60) ck.Errors.Add("The serial number can be at most 60 characters.");
            else
            {
                if (string.Equals(newSerial, q.OldSerial, StringComparison.OrdinalIgnoreCase))
                    ck.Errors.Add("The new machine has the same serial number as the old one (" + newSerial + ").");
                DataTable dup = db.GetDataTable(
                    "SELECT TOP 3 i.ServiceItemNo, ISNULL(c.ContractNo,'') AS ContractNo FROM dbo.zSCP2_Item i LEFT JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                    "WHERE LTRIM(RTRIM(i.SerialNumber)) = ? AND ISNULL(i.Inactive,'N') = 'N' AND i.ItemKey <> ? ORDER BY i.ServiceItemNo", false, newSerial, q.NewItemKey);
                foreach (DataRow r in dup.Rows)
                    ck.Errors.Add("Serial " + newSerial + " is already on active machine " + S(r["ServiceItemNo"]) +
                                  (S(r["ContractNo"]).Length > 0 ? " (" + S(r["ContractNo"]) + ")" : "") + " -- PUMS could not tell them apart.");
            }
            if ((q.NewRefNo ?? "").Length > 80) ck.Errors.Add("Ref No can be at most 80 characters.");
            if ((q.Remark ?? "").Length > 500) ck.Errors.Add("Remark can be at most 500 characters.");

            // ---- the meters ----
            if (q.Meters.Count == 0) ck.Warnings.Add(oldNo + " has no meters: the new machine gets none either.");
            foreach (ReplaceMeterLine x in q.Meters)
            {
                if (x.IsRead && x.NewInitialReading < 0m) ck.Errors.Add(x.MeterTypeCode + ": the new machine's initial reading cannot be negative.");
                if (x.IsRental && x.Foc > 0m)
                    ck.Warnings.Add(x.MeterTypeCode + ": " + x.Foc.ToString("0.##", CultureInfo.InvariantCulture) + " free rental month(s) left are carried to the new machine -- " +
                                    "if " + oldNo + "'s last invoice still uses one, lower it on the new machine.");
                if (x.OpenWaives > 0)
                    ck.Warnings.Add(x.MeterTypeCode + ": " + x.OpenWaives + " open waive entr" + (x.OpenWaives == 1 ? "y stays" : "ies stay") + " on " + oldNo +
                                    " -- they come off its last invoice only.");
                if (x.MachineSerialNo.Length > 0 && !string.Equals(x.MachineSerialNo, q.OldSerial, StringComparison.OrdinalIgnoreCase))
                    ck.Errors.Add(x.MeterTypeCode + " counts unit " + x.MachineSerialNo + ", not " + q.OldSerial + " -- a multi-unit CSSI cannot be replaced here.");
            }
            bool anyRead = false, anyReading = false;
            foreach (ReplaceMeterLine x in q.Meters) if (x.IsRead) { anyRead = true; if (x.NewInitialReading > 0m) anyReading = true; }
            if (anyRead && !anyReading && q.ReplaceDate.HasValue)
                ck.Warnings.Add("No initial reading entered: the new machine's counters start from 0.");
            if (q.ConsolKey > 0 && !HasRental(q))
                ck.Errors.Add(oldNo + " is in Rental Consolidation " + q.ConsolName + " but has no rental meter to carry over.");

            // ---- the department (A/<serial> in this book) ----
            if (q.NewItemKey <= 0 && newSerial.Length > 0 && q.OldDepartment.Length > 0 &&
                string.Equals(q.OldDepartment, "A/" + q.OldSerial, StringComparison.OrdinalIgnoreCase) &&
                Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo.Dept WHERE DeptNo = ?", "A/" + newSerial)) == 0)
                ck.Warnings.Add("Department A/" + newSerial + " does not exist yet: the new machine's department is left blank (set it later if needed).");

            if (ck.Errors.Count > 0 || !q.ReplaceDate.HasValue) return ck;

            // ---- the plan ----
            string nn = newNo.Length > 0 ? newNo : "the new machine (next number)";
            ck.Plan.Add(MonthLabel(month) + ": " + oldNo + " (" + q.OldSerial + ") still bills -- its final copies (key its final reading of " + D(q.ReplaceDate) +
                        " in Meter Reading; the PUMS auto-fetch leaves it alone) and " + MonthLabel(month) + "'s rental.");
            ck.Plan.Add("From " + MonthLabel(next) + ": " + nn + " (" + newSerial + ") bills in its place; " + oldNo + " stays in the contract, inactive, " +
                        "with its readings, invoices and Billing History.");
            foreach (ReplaceMeterLine x in q.Meters)
            {
                if (x.IsRental && x.EffRentalStart.HasValue)
                {
                    int nOld = ScpStrategy.RentalPeriodN(x.EffRentalStart.Value, q.RentalBasis, month / 100, month % 100);
                    int nNew = ScpStrategy.RentalPeriodN(x.EffRentalStart.Value, q.RentalBasis, next / 100, next % 100);
                    string n = x.EffRentalMonths > 0 ? "/" + x.EffRentalMonths : "";
                    ck.Plan.Add("  Rental " + x.MeterTypeCode + " " + Money(Math.Max(x.Rate, x.MinCharges)) + ": " + MonthLabel(month) + "'s invoice (" + oldNo + ") " +
                                (q.RentalBasis == 'P' ? "pays " + MonthLabel(next) + " = " : "") + nOld + n + "; " + MonthLabel(next) + "'s invoice (new) " +
                                (q.RentalBasis == 'P' ? "pays " + MonthLabel(PeriodAdd(next, 1)) + " = " : "") + nNew + n + ". Never charged twice.");
                    if (x.EffRentalMonths > 0 && nNew > x.EffRentalMonths)
                        ck.Warnings.Add(x.MeterTypeCode + ": the rental term (" + x.EffRentalMonths + " months) is over by " + MonthLabel(next) + " -- renew the contract for the new terms.");
                }
                else if (x.IsRead)
                    ck.Plan.Add("  " + x.MeterTypeCode + " " + Money(x.Rate) + (x.Foc > 0m ? ", FOC " + x.Foc.ToString("#,##0", CultureInfo.InvariantCulture) : "") +
                                (x.RebatePct > 0m ? ", rebate " + x.RebatePct.ToString("0.##", CultureInfo.InvariantCulture) + "%" : "") +
                                (x.Ladder.Length > 0 ? ", ladder " + x.Ladder : "") + (x.HasCustomTiers ? ", own tiers" : "") +
                                ": the new machine counts from " + x.NewInitialReading.ToString("#,##0.##", CultureInfo.InvariantCulture) + " (" + D(q.ReplaceDate) + ")" +
                                "; " + oldNo + "'s last reading so far " + x.LastReading.ToString("#,##0.##", CultureInfo.InvariantCulture) +
                                (x.LastReadingDate.HasValue ? " (" + D(x.LastReadingDate) + ")" : "") + ".");
                else
                    ck.Plan.Add("  " + x.MeterTypeCode + (x.IsWaive ? " (waive)" : "") + " " + Money(Math.Max(x.Rate, x.MinCharges)) + ": carried over as it is.");
            }
            if (q.ConsolKey > 0) ck.Plan.Add("Rental Consolidation " + q.ConsolName + ": the new machine takes " + oldNo + "'s place (same line text and position).");
            if (q.ScopedRules.Count > 0)
                ck.Plan.Add("Strategy rules for " + oldNo + " (" + string.Join(", ", q.ScopedRules.ToArray()) + ") cover the new machine too.");
            string newRef = (q.NewRefNo ?? "").Trim();
            ck.Plan.Add("Carried over: line label, bill / merge groups, DO / branch / address, dates, Ref No" +
                        (newRef.Length > 0 && !string.Equals(newRef, q.OldRefNo.Trim(), StringComparison.OrdinalIgnoreCase)
                            ? " (new: " + newRef + ", was " + q.OldRefNo + ")" : " (" + q.OldRefNo + ")") + ".");
            return ck;
        }

        private static bool HasRental(ReplaceRequest q)
        {
            foreach (ReplaceMeterLine x in q.Meters) if (x.IsRental) return true;
            return false;
        }

        /// <summary>"3 readings, 2 billing stamps" when a machine has any history; "" when it has none.</summary>
        private static string HistoryOf(DBSetting db, long itemKey)
        {
            int tr = Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP_MeterTrans t JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = t.ServiceItemMeterTypeKey WHERE m.ItemKey = " + itemKey));
            int en = Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = " + itemKey));
            List<string> p = new List<string>();
            if (tr > 0) p.Add(tr + " meter reading" + (tr == 1 ? "" : "s"));
            if (en > 0) p.Add(en + " staged / billed period" + (en == 1 ? "" : "s"));
            return string.Join(", ", p.ToArray());
        }

        // ───────────────────────────── apply ─────────────────────────────

        private sealed class ReplaceConflict : Exception
        {
            public ReplaceConflict(string m) : base(m) { }
        }

        /// <summary>Columns of zSCP2_Item a replacing machine does NOT take from the machine it replaces: identity,
        /// the machine's own facts (number, serial, model, grade, notes, purchase, PM history) and the link itself.
        /// Every other column -- line label, bill / merge groups, DO / branch / address, dates, billing day, agent,
        /// area, term, contract type, machine mode, PM schedule -- is carried, including columns added later.</summary>
        private static readonly string[] NOT_CARRIED = new string[]
        {
            "ItemKey", "ContractKey", "ServiceItemNo", "SerialNumber", "Description", "DepartmentCode", "Pos", "Inactive", "LastModified",
            "ItemCode", "GradeCode", "Note", "Remark1", "Remark2", "PMStartDate", "PMLastServiceDate", "PMNextServiceDate", "PurchaseDate",
            "OwnerDebtorCode", "MultiMachine", "IsGroupItem", "InactiveDate", "InactiveReason", "ReplacesItemKey", "ReplacedDate", "ReplaceFromPeriod", "ReferenceNo"
        };

        /// <summary>Meter columns a new meter does not copy: identity, owner, reading and unit.</summary>
        private static readonly string[] METER_NOT_COPIED = new string[] { "ItemMeterKey", "ItemKey", "LastModified", "InitialReading", "MachineSerialNo" };

        /// <summary>
        /// Replace the old machine. One transaction: the old machine and contract are re-read with locks and must be as
        /// loaded (still active, not replaced, no later period billed); the new machine is created (or the contract-less
        /// one attached) right below it, with the old one's terms and its own initial readings; the old one is set
        /// inactive from the replace date; the consolidation membership moves; the audit is written. Throws with the
        /// reason when it cannot be done -- nothing is written then.
        /// </summary>
        public static ReplaceResult Apply(DBSetting db, ReplaceRequest q)
        {
            ReplaceCheckResult ck = Check(db, q);
            if (!ck.Ok) throw new InvalidOperationException(string.Join("\r\n", ck.Errors.ToArray()));
            DateTime d = q.ReplaceDate.Value.Date;
            int first = FirstNewPeriod(d, q.OldBillingDay), last = PeriodAdd(first, -1);
            string by = string.IsNullOrEmpty(q.User) ? ScpContractAudit.CurrentUser() : q.User;
            ReplaceResult res = new ReplaceResult();
            res.ChangeSet = Guid.NewGuid();
            // a new machine's number is drawn first (the numbering has its own transaction, as the contract form does)
            string newNo = q.NewItemKey > 0 ? "" : (q.NewServiceItemNo ?? "").Trim();
            if (q.NewItemKey <= 0 && newNo.Length == 0) newNo = ScpDocNo.Next(db, ScpDocNo.DOCTYPE_SERVICE_ITEM);
            string newSerial = (q.NewSerial ?? "").Trim();

            try
            {
                using (SqlConnection cn = new SqlConnection(db.ConnectionString))
                {
                    cn.Open();
                    using (SqlTransaction tx = cn.BeginTransaction("ReplaceMachine"))
                    {
                        try
                        {
                            // ---- re-read under locks ----
                            object ci = Scalar(cn, tx, "SELECT ISNULL(Inactive,'N') FROM dbo.zSCP2_Contract WITH (UPDLOCK, HOLDLOCK) WHERE ContractKey = @ck", "@ck", q.ContractKey);
                            if (ci == null || ci == DBNull.Value) throw new ReplaceConflict("The contract no longer exists.");
                            if (Convert.ToString(ci) == "Y") throw new ReplaceConflict("The contract was made inactive since this was opened.");
                            DataTable o = Table(cn, tx, "SELECT ContractKey, ISNULL(Inactive,'N') AS Inactive, ISNULL(SerialNumber,'') AS SerialNumber FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ItemKey = @k", "@k", q.OldItemKey);
                            if (o.Rows.Count == 0 || o.Rows[0]["ContractKey"] == DBNull.Value || Convert.ToInt64(o.Rows[0]["ContractKey"]) != q.ContractKey)
                                throw new ReplaceConflict(q.OldServiceItemNo + " is no longer in this contract.");
                            if (S(o.Rows[0]["Inactive"]) == "Y") throw new ReplaceConflict(q.OldServiceItemNo + " was made inactive since this was opened.");
                            if (Scalar(cn, tx, "SELECT TOP 1 ItemKey FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ReplacesItemKey = @k", "@k", q.OldItemKey) != null)
                                throw new ReplaceConflict(q.OldServiceItemNo + " was replaced since this was opened.");
                            object lp = Scalar(cn, tx, "SELECT MAX(e.PeriodYear * 100 + e.PeriodMonth) FROM dbo.zSCP2_MeterEntry e WITH (UPDLOCK, HOLDLOCK) " +
                                               "JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = @k " +
                                               "AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '')", "@k", q.OldItemKey);
                            int lastNow = lp == null || lp == DBNull.Value ? 0 : Convert.ToInt32(lp);
                            if (lastNow != q.OldLastBilledPeriod)
                                throw new ReplaceConflict(q.OldServiceItemNo + " was invoiced since this was opened (" + MonthLabel(lastNow) + ") -- open it again.");
                            if (lastNow > last) throw new ReplaceConflict(q.OldServiceItemNo + " is already invoiced for " + MonthLabel(lastNow) + ".");

                            // ---- the new machine ----
                            long newKey;
                            List<string> cols = Columns(cn, tx, "zSCP2_Item", NOT_CARRIED);
                            string refNo = (q.NewRefNo ?? "").Trim().Length > 0 ? q.NewRefNo.Trim() : q.OldRefNo;
                            if (q.NewItemKey > 0)
                            {
                                DataTable n = Table(cn, tx, "SELECT ContractKey, ISNULL(Inactive,'N') AS Inactive, ReplacesItemKey, ServiceItemNo, ISNULL(SerialNumber,'') AS SerialNumber " +
                                                            "FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ItemKey = @k", "@k", q.NewItemKey);
                                if (n.Rows.Count == 0) throw new ReplaceConflict("The machine picked no longer exists.");
                                if (n.Rows[0]["ContractKey"] != DBNull.Value) throw new ReplaceConflict(S(n.Rows[0]["ServiceItemNo"]) + " was put in a contract since this was opened.");
                                if (S(n.Rows[0]["Inactive"]) == "Y" || n.Rows[0]["ReplacesItemKey"] != DBNull.Value)
                                    throw new ReplaceConflict(S(n.Rows[0]["ServiceItemNo"]) + " changed since this was opened.");
                                if (Convert.ToInt32(Scalar(cn, tx, "SELECT (SELECT COUNT(*) FROM dbo.zSCP_MeterTrans t JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = t.ServiceItemMeterTypeKey WHERE m.ItemKey = @k) + " +
                                                            "(SELECT COUNT(*) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey WHERE m.ItemKey = @k)", "@k", q.NewItemKey)) > 0)
                                    throw new ReplaceConflict(S(n.Rows[0]["ServiceItemNo"]) + " has readings now -- pick a machine without history.");
                                newKey = q.NewItemKey;
                                newNo = S(n.Rows[0]["ServiceItemNo"]);
                                newSerial = S(n.Rows[0]["SerialNumber"]).Trim();
                                // its own unused meters make way for the old machine's terms
                                Exec(cn, tx, "DELETE p FROM dbo.zSCP2_ItemMeterPrice p JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = p.ItemMeterKey WHERE m.ItemKey = @k", "@k", newKey);
                                if (Int(Scalar(cn, tx, "SELECT CASE WHEN OBJECT_ID('dbo.zSCP2_MeterWaive','U') IS NULL THEN 0 ELSE 1 END")) == 1)
                                    Exec(cn, tx, "DELETE w FROM dbo.zSCP2_MeterWaive w JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = w.ItemMeterKey WHERE m.ItemKey = @k", "@k", newKey);
                                Exec(cn, tx, "DELETE FROM dbo.zSCP2_ItemMeter WHERE ItemKey = @k", "@k", newKey);
                                StringBuilder set = new StringBuilder();
                                foreach (string c in cols) set.Append("n.[").Append(c).Append("] = o.[").Append(c).Append("], ");
                                using (SqlCommand cmd = new SqlCommand(
                                    "UPDATE n SET " + set + "n.ContractKey = @ck, n.ReferenceNo = @ref, n.ReplacesItemKey = @old, n.ReplacedDate = @d, n.ReplaceFromPeriod = @fp, " +
                                    "n.Inactive = 'N', n.InactiveDate = NULL, n.InactiveReason = NULL, n.OwnerDebtorCode = '', n.LastModified = GETDATE() " +
                                    "FROM dbo.zSCP2_Item n JOIN dbo.zSCP2_Item o ON o.ItemKey = @old WHERE n.ItemKey = @new", cn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@ck", q.ContractKey);
                                    cmd.Parameters.AddWithValue("@ref", refNo ?? "");
                                    cmd.Parameters.AddWithValue("@old", q.OldItemKey);
                                    cmd.Parameters.AddWithValue("@d", d);
                                    cmd.Parameters.AddWithValue("@fp", first);
                                    cmd.Parameters.AddWithValue("@new", newKey);
                                    cmd.ExecuteNonQuery();
                                }
                                res.Done.Add("Attached " + newNo + " (" + newSerial + ") to " + q.ContractNo + ".");
                            }
                            else
                            {
                                if (Int(Scalar(cn, tx, "SELECT COUNT(*) FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ServiceItemNo = @no", "@no", newNo)) > 0)
                                    throw new ReplaceConflict(newNo + " already exists.");
                                string dept = "";
                                if (q.OldDepartment.Length > 0 && string.Equals(q.OldDepartment, "A/" + q.OldSerial, StringComparison.OrdinalIgnoreCase))
                                {
                                    if (Int(Scalar(cn, tx, "SELECT COUNT(*) FROM dbo.Dept WHERE DeptNo = @d", "@d", "A/" + newSerial)) > 0) dept = "A/" + newSerial;
                                }
                                else dept = q.OldDepartment;
                                string itemCode = (q.NewItemCode ?? "").Trim().Length > 0 ? q.NewItemCode.Trim() : q.OldItemCode;
                                string desc = (q.NewDescription ?? "").Trim().Length > 0 ? q.NewDescription.Trim() : q.OldDescription;
                                StringBuilder ins = new StringBuilder(), sel = new StringBuilder();
                                foreach (string c in cols) { ins.Append("[").Append(c).Append("], "); sel.Append("o.[").Append(c).Append("], "); }
                                using (SqlCommand cmd = new SqlCommand(
                                    "INSERT INTO dbo.zSCP2_Item (" + ins + "ContractKey, ServiceItemNo, SerialNumber, Description, DepartmentCode, Pos, Inactive, ItemCode, " +
                                    "ReferenceNo, PMStartDate, ReplacesItemKey, ReplacedDate, ReplaceFromPeriod, LastModified) " +
                                    "SELECT " + sel + "@ck, @no, @sn, @desc, @dept, o.Pos, 'N', @ic, @ref, CASE WHEN ISNULL(o.PMActive,'N') = 'Y' THEN @d END, @old, @d, @fp, GETDATE() " +
                                    "FROM dbo.zSCP2_Item o WHERE o.ItemKey = @old; SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@ck", q.ContractKey);
                                    cmd.Parameters.AddWithValue("@no", newNo);
                                    cmd.Parameters.AddWithValue("@sn", newSerial);
                                    cmd.Parameters.AddWithValue("@desc", desc ?? "");
                                    cmd.Parameters.AddWithValue("@dept", dept ?? "");
                                    cmd.Parameters.AddWithValue("@ic", itemCode ?? "");
                                    cmd.Parameters.AddWithValue("@ref", refNo ?? "");
                                    cmd.Parameters.AddWithValue("@d", d);
                                    cmd.Parameters.AddWithValue("@fp", first);
                                    cmd.Parameters.AddWithValue("@old", q.OldItemKey);
                                    newKey = Convert.ToInt64(cmd.ExecuteScalar());
                                }
                                res.Done.Add("Created " + newNo + " (" + newSerial + ") in " + q.ContractNo + ".");
                            }
                            res.NewItemKey = newKey;
                            res.NewServiceItemNo = newNo;
                            object dupSerial = Scalar(cn, tx, "SELECT TOP 1 ServiceItemNo FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(SerialNumber)) = @sn " +
                                                      "AND ISNULL(Inactive,'N') = 'N' AND ItemKey <> @k", "@sn", newSerial, "@k", newKey);
                            if (dupSerial != null) throw new ReplaceConflict("Serial " + newSerial + " was put on " + Convert.ToString(dupSerial) + " since this was opened.");

                            // ---- right below the old machine ----
                            PlaceAfter(cn, tx, q.ContractKey, q.OldItemKey, newKey);

                            // ---- the meters: the old machine's terms, the new machine's own readings ----
                            List<string> mcols = Columns(cn, tx, "zSCP2_ItemMeter", METER_NOT_COPIED);
                            StringBuilder mi = new StringBuilder(), ms = new StringBuilder();
                            foreach (string c in mcols) { mi.Append("[").Append(c).Append("], "); ms.Append("[").Append(c).Append("], "); }
                            List<string> pcols = Columns(cn, tx, "zSCP2_ItemMeterPrice", new string[] { "ItemMeterPriceKey", "ItemMeterKey" });
                            string pc = string.Join(", ", pcols.ConvertAll(delegate (string c) { return "[" + c + "]"; }).ToArray());
                            foreach (ReplaceMeterLine x in q.Meters)
                            {
                                decimal init = x.IsRead ? x.NewInitialReading : 0m;
                                long nm;
                                using (SqlCommand cmd = new SqlCommand(
                                    "INSERT INTO dbo.zSCP2_ItemMeter (" + mi + "ItemKey, InitialReading, MachineSerialNo, LastModified) " +
                                    "SELECT " + ms + "@ni, @ir, @ms, GETDATE() FROM dbo.zSCP2_ItemMeter WHERE ItemMeterKey = @om; SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@ni", newKey);
                                    cmd.Parameters.AddWithValue("@ir", init);
                                    cmd.Parameters.AddWithValue("@ms", x.MachineSerialNo.Length > 0 ? newSerial : "");
                                    cmd.Parameters.AddWithValue("@om", x.OldItemMeterKey);
                                    object nk = cmd.ExecuteScalar();
                                    if (nk == null || nk == DBNull.Value) throw new ReplaceConflict("Meter " + x.MeterTypeCode + " of " + q.OldServiceItemNo + " changed since this was opened.");
                                    nm = Convert.ToInt64(nk);
                                }
                                if (pcols.Count > 0)
                                    Exec(cn, tx, "INSERT INTO dbo.zSCP2_ItemMeterPrice (ItemMeterKey, " + pc + ") SELECT @nm, " + pc +
                                                 " FROM dbo.zSCP2_ItemMeterPrice WHERE ItemMeterKey = @om", "@nm", nm, "@om", x.OldItemMeterKey);
                                if (x.IsRead)
                                {
                                    // the new counter's own start, dated the replace day: next month's invoice prints it as the previous reading
                                    using (SqlCommand cmd = new SqlCommand(
                                        "INSERT INTO dbo.zSCP_MeterTrans (ServiceItemMeterTypeKey, ServiceItemKey, MeterTypeCode, MeterTransDate, MeterTransReading, " +
                                        "SalesInvoiceDocKey, Remark, LastModified) VALUES (@nm, @ni, @mt, @d, @r, NULL, @rem, GETDATE())", cn, tx))
                                    {
                                        cmd.Parameters.AddWithValue("@nm", nm);
                                        cmd.Parameters.AddWithValue("@ni", newKey);
                                        cmd.Parameters.AddWithValue("@mt", x.MeterTypeCode);
                                        cmd.Parameters.AddWithValue("@d", d);
                                        cmd.Parameters.AddWithValue("@r", init);
                                        cmd.Parameters.AddWithValue("@rem", Cut("Initial reading -- replaces " + q.OldServiceItemNo + " (Replace Machine)", 200));
                                        cmd.ExecuteNonQuery();
                                    }
                                }
                                res.Done.Add("Meter " + x.MeterTypeCode + (x.IsRead ? " from " + init.ToString("#,##0.##", CultureInfo.InvariantCulture) : "") + ".");
                            }

                            // ---- the old machine: inactive from the replace date ----
                            string reason = Cut(REASON_PREFIX + newNo, 200);
                            Exec(cn, tx, "UPDATE dbo.zSCP2_Item SET Inactive = 'Y', InactiveDate = @d, InactiveReason = @r, LastModified = GETDATE() WHERE ItemKey = @k",
                                 "@d", d, "@r", reason, "@k", q.OldItemKey);
                            res.Done.Add(q.OldServiceItemNo + " inactive from " + D(d) + " (" + reason + ").");

                            // ---- ownership history ----
                            Exec(cn, tx, "UPDATE dbo.zSCP2_ItemDebtorHistory SET EndDate = @d, LastModified = GETDATE() WHERE ItemKey = @k AND EndDate IS NULL", "@d", d, "@k", q.OldItemKey);
                            Exec(cn, tx, "UPDATE dbo.zSCP2_ItemDebtorHistory SET EndDate = @d, LastModified = GETDATE() WHERE ItemKey = @k AND EndDate IS NULL", "@d", d, "@k", newKey);
                            Exec(cn, tx, "INSERT INTO dbo.zSCP2_ItemDebtorHistory (ItemKey, ServiceItemNo, DebtorCode, GradeCode, ContractNo, StartDate, Remark, LastModified) " +
                                         "VALUES (@k, @no, @deb, '', @cno, @d, @rem, GETDATE())",
                                 "@k", newKey, "@no", newNo, "@deb", q.DebtorCode, "@cno", q.ContractNo, "@d", d, "@rem", Cut("Replaces " + q.OldServiceItemNo, 200));

                            // ---- Rental Consolidation: the new machine takes the old one's place (decided here, not from the load) ----
                            int moved = 0;
                            if (Int(Scalar(cn, tx, "SELECT CASE WHEN OBJECT_ID('dbo.zSCP2_RentalConsolItem','U') IS NULL THEN 0 ELSE 1 END")) == 1)
                                moved = Exec(cn, tx, "UPDATE dbo.zSCP2_RentalConsolItem SET ItemKey = @n WHERE ItemKey = @o", "@n", newKey, "@o", q.OldItemKey);
                            if (moved > 0) res.Done.Add("Rental Consolidation" + (q.ConsolName.Length > 0 ? " " + q.ConsolName : "") + ": " + newNo + " in " + q.OldServiceItemNo + "'s place.");

                            // ---- strategy rules that name the old machine name the new one too (the old one keeps its last period) ----
                            List<string> rulesCarried = new List<string>();
                            foreach (DataRow rr in Table(cn, tx, "SELECT ContractRuleKey, ISNULL(RuleKind,'') AS RuleKind, ISNULL(ServiceItemKeys,'') AS Keys " +
                                                                 "FROM dbo.zSCP2_ContractStrategyRule WITH (UPDLOCK) WHERE ContractKey = @ck", "@ck", q.ContractKey).Rows)
                            {
                                List<long> keys = new List<long>();
                                ScpStrategy.ParseItemKeys(S(rr["Keys"]), keys);
                                if (!keys.Contains(q.OldItemKey) || keys.Contains(newKey)) continue;
                                keys.Add(newKey);
                                string joined = ScpStrategy.JoinItemKeys(keys);
                                Exec(cn, tx, "UPDATE dbo.zSCP2_ContractStrategyRule SET ServiceItemKeys = @k, LastModified = GETDATE() WHERE ContractRuleKey = @r",
                                     "@k", joined, "@r", Convert.ToInt64(rr["ContractRuleKey"]));
                                rulesCarried.Add(S(rr["RuleKind"]) + " #" + S(rr["ContractRuleKey"]));
                                ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, newKey, null, res.ChangeSet, SOURCE,
                                                          "StrategyRule#" + S(rr["ContractRuleKey"]) + ".ServiceItemKeys", S(rr["Keys"]), joined, by);
                            }
                            if (rulesCarried.Count > 0) res.Done.Add("Strategy rules " + string.Join(", ", rulesCarried.ToArray()) + " cover " + newNo + " too.");

                            // ---- audit ----
                            Audit(cn, tx, q.ContractKey, q.ContractNo, q.OldItemKey, res.ChangeSet, "Inactive", "N", "Y", by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, q.OldItemKey, res.ChangeSet, "InactiveDate", "", d.ToString("yyyy-MM-dd"), by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, q.OldItemKey, res.ChangeSet, "InactiveReason", "", reason, by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, q.OldItemKey, res.ChangeSet, "ReplacedBy", "", newNo + " (" + newSerial + ")", by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, q.NewItemKey > 0 ? "ATTACHED" : "CREATED", "", newNo + " (" + newSerial + ")", by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, "ReplacesItemKey", "", q.OldItemKey + " " + q.OldServiceItemNo + " (" + q.OldSerial + ")", by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, "ReplacedDate", "", d.ToString("yyyy-MM-dd"), by);
                            Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, "ReplaceFromPeriod", "", first.ToString(CultureInfo.InvariantCulture), by);
                            if (moved > 0)
                                Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, "RentalConsolMember", q.OldServiceItemNo, newNo + " (" + q.ConsolName + ")", by);
                            if ((q.Remark ?? "").Trim().Length > 0)
                                Audit(cn, tx, q.ContractKey, q.ContractNo, newKey, res.ChangeSet, "ReplaceRemark", "", q.Remark.Trim(), by);
                            tx.Commit();
                        }
                        catch { try { tx.Rollback(); } catch { } throw; }
                    }
                }
            }
            catch (ReplaceConflict ex) { throw new InvalidOperationException(ex.Message); }
            return res;
        }

        /// <summary>
        /// Record a swap that already happened, before the plug-in billed it (phase 3 of the V8 migration): the old
        /// machine is created INACTIVE inside the contract of the machine that replaced it (right above it), with its
        /// meters (its old terms) and its last billed readings, and linked. The new machine's own meters and terms are
        /// not touched (it is already billing -- and may have been renewed since). Running it again changes nothing.
        /// Returns the old machine's ItemKey.
        /// </summary>
        public static long RecordPast(DBSetting db, ReplacePastRequest p, out bool already, List<string> log)
        {
            already = false;
            if (!HasColumns(db)) throw new InvalidOperationException("This book does not have the Replace Machine columns (02_Update_zSCP2_Item_v15_Replace.sql).");
            if (p == null || p.ContractKey <= 0 || p.NewItemKey <= 0) throw new InvalidOperationException("Nothing to record.");
            string oldNo = (p.OldServiceItemNo ?? "").Trim();
            if (oldNo.Length == 0 || oldNo.Length > 50) throw new InvalidOperationException("The old machine needs its CSSI number (at most 50 characters).");
            if ((p.OldSerial ?? "").Trim().Length == 0) throw new InvalidOperationException("The old machine needs its serial number.");
            string by = string.IsNullOrEmpty(p.User) ? ScpContractAudit.CurrentUser() : p.User;
            DateTime d = p.ReplaceDate.Date;
            Guid cs = Guid.NewGuid();
            using (SqlConnection cn = new SqlConnection(db.ConnectionString))
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction("ReplaceMachinePast"))
                {
                    try
                    {
                        DataTable c = Table(cn, tx, "SELECT ContractNo, DebtorCode, ISNULL(BillingDay,0) AS BillingDay FROM dbo.zSCP2_Contract WITH (UPDLOCK, HOLDLOCK) WHERE ContractKey = @k", "@k", p.ContractKey);
                        if (c.Rows.Count == 0) throw new InvalidOperationException("Contract " + p.ContractKey + " does not exist.");
                        string cno = S(c.Rows[0]["ContractNo"]), debtor = S(c.Rows[0]["DebtorCode"]);
                        DataTable n = Table(cn, tx, "SELECT ServiceItemNo, ISNULL(SerialNumber,'') AS SerialNumber, ContractKey, ISNULL(Inactive,'N') AS Inactive, ReplacesItemKey, ReplacedDate, BillingDayOverride " +
                                                    "FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ItemKey = @k", "@k", p.NewItemKey);
                        if (n.Rows.Count == 0 || n.Rows[0]["ContractKey"] == DBNull.Value || Convert.ToInt64(n.Rows[0]["ContractKey"]) != p.ContractKey)
                            throw new InvalidOperationException("The replacing machine is not in contract " + cno + ".");
                        string newNo = S(n.Rows[0]["ServiceItemNo"]);
                        DataTable ex = Table(cn, tx, "SELECT ItemKey, ContractKey, ISNULL(Inactive,'N') AS Inactive FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ServiceItemNo = @no", "@no", oldNo);
                        if (ex.Rows.Count > 0)
                        {
                            long ok = Convert.ToInt64(ex.Rows[0]["ItemKey"]);
                            bool linked = n.Rows[0]["ReplacesItemKey"] != DBNull.Value && Convert.ToInt64(n.Rows[0]["ReplacesItemKey"]) == ok
                                          && n.Rows[0]["ReplacedDate"] != DBNull.Value && Convert.ToDateTime(n.Rows[0]["ReplacedDate"]).Date == d
                                          && S(ex.Rows[0]["Inactive"]) == "Y" && ex.Rows[0]["ContractKey"] != DBNull.Value && Convert.ToInt64(ex.Rows[0]["ContractKey"]) == p.ContractKey;
                            if (!linked) throw new InvalidOperationException(oldNo + " already exists in the book and is not recorded as replaced by " + newNo + " on " + D(d) + " -- check it by hand.");
                            tx.Rollback();
                            already = true;
                            if (log != null) log.Add(oldNo + " is already recorded as replaced by " + newNo + " on " + D(d) + ": nothing to do.");
                            return ok;
                        }
                        if (n.Rows[0]["ReplacesItemKey"] != DBNull.Value) throw new InvalidOperationException(newNo + " already replaced another machine.");
                        if (S(n.Rows[0]["Inactive"]) == "Y") throw new InvalidOperationException(newNo + " is inactive.");
                        // the old machine had the new one's billing day (same contract): its last period, the new one's first
                        int bday = n.Rows[0]["BillingDayOverride"] != DBNull.Value ? Int(n.Rows[0]["BillingDayOverride"]) : Int(c.Rows[0]["BillingDay"]);
                        int first = FirstNewPeriod(d, bday);
                        object early = Scalar(cn, tx, "SELECT MIN(e.PeriodYear * 100 + e.PeriodMonth) FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                                              "WHERE m.ItemKey = @k AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '')", "@k", p.NewItemKey);
                        if (early != null && Convert.ToInt32(early) < first)
                            throw new InvalidOperationException(newNo + " is already invoiced for " + MonthLabel(Convert.ToInt32(early)) + ", before its first period " + MonthLabel(first) +
                                                                " after a replace on " + D(d) + " -- check the date.");
                        foreach (ReplacePastMeter m in p.Meters)
                            if (Int(Scalar(cn, tx, "SELECT COUNT(*) FROM dbo.zSCP_MeterType WHERE MeterTypeCode = @t", "@t", m.MeterTypeCode)) == 0)
                                throw new InvalidOperationException("Meter type " + m.MeterTypeCode + " does not exist.");

                        // the old machine: the new one's contract context (address, branch, groups), its own facts
                        List<string> cols = Columns(cn, tx, "zSCP2_Item", NOT_CARRIED);
                        cols.Remove("ServiceStartDate"); cols.Remove("ServiceExpiryDate");
                        StringBuilder ins = new StringBuilder(), sel = new StringBuilder();
                        foreach (string col in cols) { ins.Append("[").Append(col).Append("], "); sel.Append("nw.[").Append(col).Append("], "); }
                        long oldKey;
                        string reason = Cut(REASON_PREFIX + newNo, 200);
                        using (SqlCommand cmd = new SqlCommand(
                            "INSERT INTO dbo.zSCP2_Item (" + ins + "ContractKey, ServiceItemNo, SerialNumber, Description, DepartmentCode, Pos, Inactive, ItemCode, ReferenceNo, " +
                            "ServiceStartDate, ServiceExpiryDate, InactiveDate, InactiveReason, LastModified) " +
                            "SELECT " + sel + "@ck, @no, @sn, @desc, @dept, nw.Pos, 'Y', @ic, @ref, @st, @ex, @d, @r, GETDATE() " +
                            "FROM dbo.zSCP2_Item nw WHERE nw.ItemKey = @new; SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx))
                        {
                            cmd.Parameters.AddWithValue("@ck", p.ContractKey);
                            cmd.Parameters.AddWithValue("@no", oldNo);
                            cmd.Parameters.AddWithValue("@sn", p.OldSerial.Trim());
                            cmd.Parameters.AddWithValue("@desc", Cut(p.OldDescription ?? "", 200));
                            cmd.Parameters.AddWithValue("@dept", Cut(p.OldDepartment ?? "", 30));
                            cmd.Parameters.AddWithValue("@ic", Cut(p.OldItemCode ?? "", 40));
                            cmd.Parameters.AddWithValue("@ref", Cut(p.OldRefNo ?? "", 80));
                            cmd.Parameters.AddWithValue("@st", p.OldStart.HasValue ? (object)p.OldStart.Value.Date : DBNull.Value);
                            cmd.Parameters.AddWithValue("@ex", p.OldExpiry.HasValue ? (object)p.OldExpiry.Value.Date : DBNull.Value);
                            cmd.Parameters.AddWithValue("@d", d);
                            cmd.Parameters.AddWithValue("@r", reason);
                            cmd.Parameters.AddWithValue("@new", p.NewItemKey);
                            oldKey = Convert.ToInt64(cmd.ExecuteScalar());
                        }
                        // right ABOVE the machine that replaced it
                        PlaceBefore(cn, tx, p.ContractKey, p.NewItemKey, oldKey);
                        foreach (ReplacePastMeter m in p.Meters)
                        {
                            long mk;
                            using (SqlCommand cmd = new SqlCommand(
                                "INSERT INTO dbo.zSCP2_ItemMeter (ItemKey, MeterTypeCode, MeterRole, MinimumCharges, ChargesRate, MeterMultiPriceCode, RebateQtyInPercent, FOCQty, " +
                                "InitialReading, MachineSerialNo, Description, RentalStartDate, RentalMonths, RentalBasis, LastModified) " +
                                "VALUES (@k, @t, @role, @min, @rate, @lad, @reb, @foc, @init, '', @desc, @rs, @rn, @rb, GETDATE()); SELECT CAST(SCOPE_IDENTITY() AS bigint);", cn, tx))
                            {
                                cmd.Parameters.AddWithValue("@k", oldKey);
                                cmd.Parameters.AddWithValue("@t", m.MeterTypeCode);
                                cmd.Parameters.AddWithValue("@role", (m.MeterRole ?? "NA").Trim().ToUpperInvariant());
                                cmd.Parameters.AddWithValue("@min", m.MinCharges);
                                cmd.Parameters.AddWithValue("@rate", m.Rate);
                                cmd.Parameters.AddWithValue("@lad", m.Ladder ?? "");
                                cmd.Parameters.AddWithValue("@reb", m.RebatePct);
                                cmd.Parameters.AddWithValue("@foc", m.Foc);
                                cmd.Parameters.AddWithValue("@init", m.InitialReading);
                                cmd.Parameters.AddWithValue("@desc", Cut(m.Description ?? "", 200));
                                cmd.Parameters.AddWithValue("@rs", m.RentalStart.HasValue ? (object)m.RentalStart.Value.Date : DBNull.Value);
                                cmd.Parameters.AddWithValue("@rn", m.RentalMonths);
                                cmd.Parameters.AddWithValue("@rb", m.RentalBasis == 'P' ? "P" : "A");
                                mk = Convert.ToInt64(cmd.ExecuteScalar());
                            }
                            if (m.LastReading.HasValue && m.LastReadingDate.HasValue)
                                Exec(cn, tx, "INSERT INTO dbo.zSCP_MeterTrans (ServiceItemMeterTypeKey, ServiceItemKey, MeterTypeCode, MeterTransDate, MeterTransReading, SalesInvoiceDocKey, Remark, LastModified) " +
                                             "VALUES (@mk, @k, @t, @d, @r, NULL, @rem, GETDATE())",
                                     "@mk", mk, "@k", oldKey, "@t", m.MeterTypeCode, "@d", m.LastReadingDate.Value, "@r", m.LastReading.Value, "@rem", Cut(m.LastReadingRemark ?? "", 200));
                        }
                        Exec(cn, tx, "UPDATE dbo.zSCP2_Item SET ReplacesItemKey = @o, ReplacedDate = @d, ReplaceFromPeriod = @fp, LastModified = GETDATE() WHERE ItemKey = @n",
                             "@o", oldKey, "@d", d, "@fp", first, "@n", p.NewItemKey);
                        Exec(cn, tx, "INSERT INTO dbo.zSCP2_ItemDebtorHistory (ItemKey, ServiceItemNo, DebtorCode, GradeCode, ContractNo, StartDate, EndDate, Remark, LastModified) " +
                                     "VALUES (@k, @no, @deb, '', @cno, @st, @d, @rem, GETDATE())",
                             "@k", oldKey, "@no", oldNo, "@deb", debtor, "@cno", cno, "@st", p.OldStart.HasValue ? (object)p.OldStart.Value.Date : DBNull.Value, "@d", d,
                             "@rem", Cut(reason, 200));
                        Audit(cn, tx, p.ContractKey, cno, oldKey, cs, "CREATED", "", oldNo + " (" + p.OldSerial.Trim() + "), inactive: " + reason, by);
                        Audit(cn, tx, p.ContractKey, cno, oldKey, cs, "InactiveDate", "", d.ToString("yyyy-MM-dd"), by);
                        Audit(cn, tx, p.ContractKey, cno, p.NewItemKey, cs, "ReplacesItemKey", "", oldKey + " " + oldNo + " (" + p.OldSerial.Trim() + ")", by);
                        Audit(cn, tx, p.ContractKey, cno, p.NewItemKey, cs, "ReplacedDate", "", d.ToString("yyyy-MM-dd"), by);
                        if ((p.Remark ?? "").Trim().Length > 0) Audit(cn, tx, p.ContractKey, cno, p.NewItemKey, cs, "ReplaceRemark", "", p.Remark.Trim(), by);
                        tx.Commit();
                        if (log != null) log.Add("Recorded " + oldNo + " (" + p.OldSerial.Trim() + ") in " + cno + ", inactive from " + D(d) + ", replaced by " + newNo +
                                                 "; " + p.Meters.Count + " meter(s); ItemKey " + oldKey + ".");
                        return oldKey;
                    }
                    catch { try { tx.Rollback(); } catch { } throw; }
                }
            }
        }

        /// <summary>
        /// The contract screen's save, inside its transaction: "" when the save may go on, else why not. A screen opened
        /// before a replacement (or another window) would otherwise detach the new machine -- it is not in its list -- and
        /// write the replaced machine back as active. Refused: a replacing machine of this contract the screen has never
        /// seen, and a replaced machine the screen would save as active.
        /// </summary>
        public static string SaveConflict(SqlConnection cn, SqlTransaction tx, long contractKey, ICollection<long> known, IDictionary<long, bool> activeOnScreen)
        {
            if (contractKey <= 0) return "";
            if (Int(Scalar(cn, tx, "SELECT CASE WHEN COL_LENGTH('dbo.zSCP2_Item','ReplacesItemKey') IS NULL THEN 0 ELSE 1 END")) == 0) return "";
            DataTable t = Table(cn, tx,
                "SELECT i.ItemKey, i.ServiceItemNo, i.ReplacesItemKey, " +
                "  (SELECT TOP 1 n.ServiceItemNo FROM dbo.zSCP2_Item n WHERE n.ReplacesItemKey = i.ItemKey AND n.ContractKey = i.ContractKey) AS ReplacedBy " +
                "FROM dbo.zSCP2_Item i WITH (UPDLOCK, HOLDLOCK) WHERE i.ContractKey = @ck", "@ck", contractKey);
            foreach (DataRow r in t.Rows)
            {
                long k = Convert.ToInt64(r["ItemKey"]);
                if (r["ReplacesItemKey"] != DBNull.Value && (known == null || !known.Contains(k)))
                    return S(r["ServiceItemNo"]) + " was put in this contract by a machine replacement after this screen was opened. " +
                           "Close the contract and open it again (nothing was saved).";
                bool active;
                if (r["ReplacedBy"] != DBNull.Value && activeOnScreen != null && activeOnScreen.TryGetValue(k, out active) && active)
                    return S(r["ServiceItemNo"]) + " was replaced by " + S(r["ReplacedBy"]) + ": it stays inactive (the billing never takes it after its last month). " +
                           "Close the contract and open it again (nothing was saved).";
            }
            return "";
        }

        /// <summary>The contract's machines in order (Pos, ItemKey), with <paramref name="newKey"/> moved right after
        /// <paramref name="oldKey"/>, renumbered 0..n-1 -- the contract screen saves them in that order too.</summary>
        private static void PlaceAfter(SqlConnection cn, SqlTransaction tx, long contractKey, long oldKey, long newKey)
        {
            Place(cn, tx, contractKey, oldKey, newKey, true);
        }

        private static void PlaceBefore(SqlConnection cn, SqlTransaction tx, long contractKey, long anchorKey, long movedKey)
        {
            Place(cn, tx, contractKey, anchorKey, movedKey, false);
        }

        private static void Place(SqlConnection cn, SqlTransaction tx, long contractKey, long anchor, long moved, bool after)
        {
            DataTable t = Table(cn, tx, "SELECT ItemKey, Pos FROM dbo.zSCP2_Item WITH (UPDLOCK) WHERE ContractKey = @ck ORDER BY Pos, ItemKey", "@ck", contractKey);
            List<long> order = new List<long>();
            Dictionary<long, int> was = new Dictionary<long, int>();
            foreach (DataRow r in t.Rows)
            {
                long k = Convert.ToInt64(r["ItemKey"]);
                was[k] = Convert.ToInt32(r["Pos"]);
                if (k != moved) order.Add(k);
            }
            int at = order.IndexOf(anchor);
            if (at < 0) order.Add(moved);
            else order.Insert(after ? at + 1 : at, moved);
            for (int i = 0; i < order.Count; i++)
            {
                int p;
                if (was.TryGetValue(order[i], out p) && p == i) continue;
                Exec(cn, tx, "UPDATE dbo.zSCP2_Item SET Pos = @p WHERE ItemKey = @k", "@p", i, "@k", order[i]);
            }
        }

        private static void Audit(SqlConnection cn, SqlTransaction tx, long ck, string cno, long itemKey, Guid cs, string field, string ov, string nv, string by)
        {
            ScpContractAudit.WriteRow(cn, tx, ck, cno, itemKey, null, cs, SOURCE, field, ov, nv, by);
        }

        /// <summary>The writable columns of a table, without the ones named.</summary>
        private static List<string> Columns(SqlConnection cn, SqlTransaction tx, string table, string[] without)
        {
            List<string> skip = new List<string>(without);
            List<string> cols = new List<string>();
            DataTable t = Table(cn, tx, "SELECT name FROM sys.columns WHERE object_id = OBJECT_ID(@t) AND is_identity = 0 AND is_computed = 0 " +
                                        "AND system_type_id <> 189 ORDER BY column_id", "@t", "dbo." + table);
            foreach (DataRow r in t.Rows)
            {
                string c = S(r["name"]);
                bool drop = false;
                foreach (string s in skip) if (string.Equals(s, c, StringComparison.OrdinalIgnoreCase)) { drop = true; break; }
                if (!drop) cols.Add(c);
            }
            return cols;
        }

        // ───────────────────────────── helpers ─────────────────────────────

        public static int Period(DateTime d) { return d.Year * 100 + d.Month; }

        public static int PeriodAdd(int yyyymm, int months)
        {
            if (yyyymm <= 0) return 0;
            return Period(new DateTime(yyyymm / 100, yyyymm % 100, 1).AddMonths(months));
        }

        public static string MonthLabel(int yyyymm)
        {
            if (yyyymm <= 0) return "-";
            return new DateTime(yyyymm / 100, yyyymm % 100, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        private static List<string> Keys(IEnumerable<long> ks)
        {
            List<string> l = new List<string>();
            HashSet<long> seen = new HashSet<long>();
            foreach (long k in ks) if (k > 0 && seen.Add(k)) l.Add(k.ToString(CultureInfo.InvariantCulture));
            return l;
        }

        private static object Scalar(SqlConnection cn, SqlTransaction tx, string sql, params object[] nv)
        {
            using (SqlCommand cmd = new SqlCommand(sql, cn, tx))
            {
                for (int i = 0; i + 1 < nv.Length; i += 2) cmd.Parameters.AddWithValue((string)nv[i], nv[i + 1] ?? DBNull.Value);
                object o = cmd.ExecuteScalar();
                return o == DBNull.Value ? null : o;
            }
        }

        private static DataTable Table(SqlConnection cn, SqlTransaction tx, string sql, params object[] nv)
        {
            DataTable t = new DataTable();
            using (SqlCommand cmd = new SqlCommand(sql, cn, tx))
            {
                for (int i = 0; i + 1 < nv.Length; i += 2) cmd.Parameters.AddWithValue((string)nv[i], nv[i + 1] ?? DBNull.Value);
                using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(t);
            }
            return t;
        }

        private static int Exec(SqlConnection cn, SqlTransaction tx, string sql, params object[] nv)
        {
            using (SqlCommand cmd = new SqlCommand(sql, cn, tx))
            {
                for (int i = 0; i + 1 < nv.Length; i += 2) cmd.Parameters.AddWithValue((string)nv[i], nv[i + 1] ?? DBNull.Value);
                return cmd.ExecuteNonQuery();
            }
        }

        private static string Col(DataRow r, string c) { return r.Table.Columns.Contains(c) ? S(r[c]) : ""; }
        private static string Cut(string s, int n) { s = s ?? ""; return s.Length <= n ? s : s.Substring(0, n); }
        private static string D(DateTime? d) { return d.HasValue ? d.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "-"; }
        private static string S(object o) { return o == null || o == DBNull.Value ? "" : Convert.ToString(o); }
        private static decimal Dec(object o) { return o == null || o == DBNull.Value ? 0m : Convert.ToDecimal(o); }
        private static int Int(object o) { return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o); }
        private static DateTime? Dt(object o) { return o == null || o == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(o).Date; }
        private static string Money(decimal v) { return v.ToString("#,##0.00##", CultureInfo.InvariantCulture); }
    }
}
