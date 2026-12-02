using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;
using AutoCount.Data;

namespace ServiceContractPhotocopier.Classes
{
    /// <summary>One rental meter of a machine on a renewal -- or a machine that has no rental meter
    /// (<see cref="ItemMeterKey"/> 0), whose own expiry can still be carried to the new one.</summary>
    public sealed class RenewalLine
    {
        /// <summary>Renew this meter (and carry this machine's own expiry to the new one).</summary>
        public bool Tick;

        // the machine
        public long ItemKey;
        public string ServiceItemNo = "";
        public string SerialNumber = "";
        public string ItemDesc = "";
        public bool ItemInactive;
        public bool IsGroupItem;
        /// <summary>The machine's own expiry; null = it follows the contract's.</summary>
        public DateTime? ItemExpiry;
        public string ItemRefNo = "";

        // the rental meter as it is now (ItemMeterKey 0 = the machine has none)
        public long ItemMeterKey;
        public string MeterRole = "";
        public string MachineSerialNo = "";
        public string OldMeterType = "";
        public string OldMeterTypeName = "";
        public string OldDescription = "";
        public decimal OldRate;
        public decimal OldMinCharges;
        /// <summary>N and start as the invoice counts them -- the meter's own, else the term's months /
        /// the machine's service start (ScpBillingRows.Load). <see cref="StoredMonths"/> / <see cref="StoredStart"/>
        /// are what the meter row itself holds (0 / null when it relied on those fallbacks).</summary>
        public int OldMonths;
        public DateTime? OldStart;
        public int StoredMonths;
        public DateTime? StoredStart;
        /// <summary>Free rental months still on the meter (FOCQty of a rental meter).</summary>
        public decimal FreeMonthsLeft;
        /// <summary>The machine also has a rental WAIVE meter; a renewal does not change it. WaiveAmount is what
        /// it gives back a month (its own fixed amount -- not capped at the new rent).</summary>
        public bool HasWaiveMeter;
        public decimal WaiveAmount;
        /// <summary>yyyymm of the meter's last invoiced period (zSCP2_MeterEntry stamp); 0 = none.</summary>
        public int LastBilledPeriod;
        public string LastBilledDocNo = "";
        /// <summary>yyyymm of the last rental MONTH that invoice paid for: the period itself with the
        /// month's copies, the month after it when the contract bills its rental in advance. 0 = none.</summary>
        public int PaidUpTo;

        // the new terms
        public string NewMeterType = "";
        public decimal NewPrice;
        public int NewMonths;
        public DateTime? NewStart;

        public bool HasRental { get { return ItemMeterKey > 0; } }

        /// <summary>What the meter bills a month now: the rate, or the minimum when that is higher
        /// (the old book keeps a rental's amount in either column).</summary>
        public decimal OldPrice { get { return OldRate < OldMinCharges ? OldMinCharges : OldRate; } }

        /// <summary>The last day of the old term (start + N months - 1 day); null when open-ended.</summary>
        public DateTime? OldEnd
        {
            get { return OldStart.HasValue && OldMonths > 0 ? ScpContractRenewal.TermEnd(OldStart.Value, OldMonths) : (DateTime?)null; }
        }

        /// <summary>The last day of the new term.</summary>
        public DateTime? NewEnd
        {
            get { return NewStart.HasValue && NewMonths > 0 ? ScpContractRenewal.TermEnd(NewStart.Value, NewMonths) : (DateTime?)null; }
        }
    }

    /// <summary>A renewal as the dialog (or a tool) fills it in: the contract as it was loaded, a line
    /// per rental meter / machine, and the new contract-level terms.</summary>
    public sealed class RenewalRequest
    {
        public long ContractKey;
        public string ContractNo = "";
        public string DebtorCode = "";
        public string DebtorName = "";
        public DateTime? ContractStart;
        /// <summary>The contract's expiry as loaded (also the concurrency check at Apply).</summary>
        public DateTime? OldExpiry;
        public string OldRefNo = "";
        public bool Inactive;
        public string InactiveReason = "";
        public DateTime? InactiveDate;
        /// <summary>'A' with the month's copies, 'P' in advance (the contract's RentalBasis).</summary>
        public char RentalBasis = 'A';
        public string Note = "";
        /// <summary>yyyymm of the contract's last handled period (any meter invoiced, or a skipped month); 0 = none.</summary>
        public int LastHandledPeriod;

        public List<RenewalLine> Lines = new List<RenewalLine>();
        /// <summary>Every machine's own expiry (ItemKey -> date, null = follows the contract), for the preview.</summary>
        public Dictionary<long, DateTime?> ItemOwnExpiry = new Dictionary<long, DateTime?>();

        // the new contract-level terms
        public DateTime? NewExpiry;
        /// <summary>"" = leave the Ref No as it is.</summary>
        public string NewRefNo = "";
        public string Remark = "";

        /// <summary>The invoice the preview shows (0 = the next one, <see cref="ScpContractRenewal.NextInvoicePeriod"/>).</summary>
        public int PreviewYear, PreviewMonth;

        /// <summary>The contract was set inactive by the expiry auto-retire (and Renew will undo it).</summary>
        public bool AutoRetired
        {
            get { return Inactive && string.Equals((InactiveReason ?? "").Trim(), ScpContractRenewal.AUTO_EXPIRED_REASON, StringComparison.OrdinalIgnoreCase); }
        }
    }

    /// <summary>One line of what an invoice will print for a renewed meter.</summary>
    public sealed class RenewalPreviewLine
    {
        public long ItemMeterKey;
        public string ServiceItemNo = "";
        public string Text = "";
        public string ItemCode = "";
        public string TaxCode = "";
        public decimal Qty, UnitPrice, Amount;
        /// <summary>Why nothing prints for the meter on that invoice ("" when a line prints).</summary>
        public string NotBilled = "";
    }

    /// <summary>The checks of a renewal and the invoice it leads to. Errors stop Apply; warnings do not.</summary>
    public sealed class RenewalCheck
    {
        public List<string> Errors = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<RenewalPreviewLine> Preview = new List<RenewalPreviewLine>();
        public int PreviewYear, PreviewMonth;
        public bool Ok { get { return Errors.Count == 0; } }

        /// <summary>"OCT 2026 invoice -> MONTHLY RENTAL (1/60) NOV 2026   150.00", one per line.</summary>
        public string PreviewText()
        {
            StringBuilder sb = new StringBuilder();
            string month = PreviewYear > 0 ? ScpContractRenewal.MonthLabel(PreviewYear * 100 + PreviewMonth) : "next";
            foreach (RenewalPreviewLine p in Preview)
            {
                if (sb.Length > 0) sb.Append("\r\n");
                sb.Append(month).Append(" invoice -> ");
                if (p.NotBilled.Length > 0) sb.Append(p.ServiceItemNo).Append(": nothing (").Append(p.NotBilled).Append(")");
                else
                {
                    sb.Append(p.Text);
                    if (p.Qty != 1m) sb.Append("   ").Append(p.Qty.ToString("0.##", CultureInfo.InvariantCulture)).Append(" x ")
                        .Append(p.UnitPrice.ToString("#,##0.00##", CultureInfo.InvariantCulture));
                    sb.Append("   ").Append(p.Amount.ToString("#,##0.00", CultureInfo.InvariantCulture));
                    if (p.ItemCode.Length > 0) sb.Append("   [").Append(p.ItemCode).Append(p.TaxCode.Length > 0 ? ", " + p.TaxCode : "").Append("]");
                }
            }
            return sb.ToString();
        }

        /// <summary>Errors, warnings and the preview, for a message box or a log.</summary>
        public string Report()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string e in Errors) sb.Append("ERROR: ").Append(e).Append("\r\n");
            foreach (string w in Warnings) sb.Append("Note: ").Append(w).Append("\r\n");
            string p = PreviewText();
            if (p.Length > 0) sb.Append(p).Append("\r\n");
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>Whether a contract can be renewed now, and why -- what decides the "Renew..." button.</summary>
    public sealed class RenewalState
    {
        public bool CanRenew;
        public bool HasHistory;
        public List<string> Reasons = new List<string>();
        public string Why { get { return string.Join("; ", Reasons.ToArray()); } }
    }

    /// <summary>The result of <see cref="ScpContractRenewal.Apply"/>.</summary>
    public sealed class RenewalResult
    {
        public bool Done;
        public Guid RenewalId;
        public RenewalCheck Check;
        public int MetersRenewed, MachinesExtended;
        public bool Reactivated;
        public string Message = "";
    }

    /// <summary>
    /// Renew a contract IN PLACE: the same contract and machines carry on under new rental terms, and
    /// the old terms are kept on record.
    ///
    /// <para><b>Why.</b> The plug-in can change a machine on a contract but could not renew the same
    /// contract. Master Accounting did it by hand: CSSI 00003208 (BEEANTAH, RA-36 x 130 from 1/10/2023,
    /// in advance) was billed "MONTHLY RENTAL (1/60)" 150.00 on its October 2026 invoice (MR2610.1033)
    /// while every master still said 36 x 130. A new contract is the better way; this covers the rare case
    /// where the customer keeps the contract.</para>
    ///
    /// <para><b>What changes.</b> Per ticked rental meter: meter type (e.g. RA_36 -> RA_60), price
    /// (ChargesRate; MinimumCharges set to 0 so an old minimum cannot outrank it), N (RentalMonths) and
    /// the rental start (RentalStartDate) -- on the SAME zSCP2_ItemMeter row, so its period stamps
    /// (zSCP2_MeterEntry), meter transactions, reading log and waive entries stay linked to it. The
    /// counter restarts from the new start ("(1/60)"), in advance or with the month's copies as the
    /// contract bills (ScpBillingRows.ApplyRentalBasis). The contract's expiry (and the ticked machines'
    /// own expiry, where they have one) moves to the new one, the Ref No if a new one is given, and a
    /// contract the expiry auto-retire set inactive is active again. The contract's start, its copies'
    /// rates and everything else stay as they are.</para>
    ///
    /// <para><b>What is kept.</b> One zSCP2_ContractRenewal row per meter with the old and new values,
    /// plus zSCP2_ContractAudit rows (source RENEWAL, ChangeSetId = the renewal's id) so the contract's
    /// Change History shows it too. Old invoices are not touched: each already has its
    /// zSCP2_ContractSnapshot and reading-log rows, and zSCP_MeterTrans rows keep the meter type they
    /// were billed under.</para>
    ///
    /// <para><b>Safe to change the meter type in place?</b> zSCP2_ItemMeter.MeterTypeCode is an FK to
    /// zSCP_MeterType (the new type must exist) and is unique per machine + unit
    /// (UQ_zSCP2_ItemMeter_Machine: refused when the machine already has a meter of the new type). Nothing
    /// else keys on it: zSCP2_MeterEntry, zSCP2_MeterWaive, zSCP2_ItemMeterPrice and zSCP_MeterTrans
    /// hang off ItemMeterKey (MeterTrans keeps its own copy of the code as billed, which MeterCN_Form uses
    /// to correct an old invoice as it was). The role (RENTAL) stays.</para>
    ///
    /// <para><b>Refused.</b> A new term that starts in a month already paid for -- the meter's last
    /// stamped period, or the month after it when the rental is billed in advance (a prepaid invoice
    /// has already paid next month). See <see cref="Check"/> for the rest.</para>
    ///
    /// <para>Everything is here, not in the dialog, so a tool can do exactly what the screen does
    /// (tools\v8-migration\phase3\renewals.exe).</para>
    /// </summary>
    public static class ScpContractRenewal
    {
        public const string TABLE = "zSCP2_ContractRenewal";
        /// <summary>What the expiry auto-retire (ScpMigrations_Cls) writes into InactiveReason.</summary>
        public const string AUTO_EXPIRED_REASON = "Expired (auto)";
        public const int MAX_MONTHS = 600;
        public const int MAX_REMARK = 500;
        public const int MAX_REFNO = 80;

        // ───────────────────────────── small helpers ─────────────────────────────

        /// <summary>The last day of a term: 01/11/2026 for 60 months ends 31/10/2031. Counted from the 1st of
        /// the start month, because the invoice counts rental months by calendar month (RentalPeriodN): a
        /// start of 15/11/2026 is still month 1 in November, so its 60th month is October 2031 -- ending on
        /// 14/11/2031 would leave November 2031 billable as a 61st month.</summary>
        public static DateTime TermEnd(DateTime start, int months)
        {
            return new DateTime(start.Year, start.Month, 1).AddMonths(months).AddDays(-1);
        }

        public static int Period(DateTime d) { return d.Year * 100 + d.Month; }

        public static int PeriodAdd(int yyyymm, int months)
        {
            if (yyyymm <= 0) return 0;
            DateTime d = new DateTime(yyyymm / 100, yyyymm % 100, 1).AddMonths(months);
            return Period(d);
        }

        public static DateTime FirstOf(int yyyymm) { return new DateTime(yyyymm / 100, yyyymm % 100, 1); }

        /// <summary>"OCT 2026".</summary>
        public static string MonthLabel(int yyyymm)
        {
            if (yyyymm <= 0) return "-";
            return FirstOf(yyyymm).ToString("MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        private static string D(DateTime? d) { return d.HasValue ? d.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "-"; }

        private static string S(object o) { return o == null || o == DBNull.Value ? "" : Convert.ToString(o); }

        private static decimal Dec(object o) { return o == null || o == DBNull.Value ? 0m : Convert.ToDecimal(o); }

        private static int Int(object o) { return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o); }

        private static DateTime? Dt(object o) { return o == null || o == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(o).Date; }

        private static string Money(decimal v) { return v.ToString("#,##0.00##", CultureInfo.InvariantCulture); }

        /// <summary>A rental line of a machine -- not its waive, not a committed minimum (the same test
        /// ScpBillingRows makes of a billing row).</summary>
        public static bool IsRentalMeter(string role, string meterTypeCode, bool typeIsFlat, bool typeIsRentalWaive, decimal minCharges)
        {
            bool flat = typeIsFlat || typeIsRentalWaive;
            if (!flat) return false;
            if (ScpStrategy.IsWaiveRole(role, typeIsRentalWaive)) return false;
            if (ScpStrategy.IsCommittedMinRole(role, meterTypeCode, minCharges)) return false;
            return ScpStrategy.IsRentalRole(role, meterTypeCode);
        }

        /// <summary>May the logged-in user renew contracts? (Access right "RENEW CONTRACT".) Outside
        /// AutoCount (no session) nobody may -- a tool calls <see cref="Apply"/> itself.</summary>
        public static bool CanRenewRight()
        {
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                return s != null && s.AccessRight != null
                       && s.AccessRight.IsAccessible(AccessRightsConsts.CMD_SCP_RENEW_CONTRACT);
            }
            catch { return false; }
        }

        public static bool TableExists(DBSetting db)
        {
            try { return db.ExecuteScalar("SELECT OBJECT_ID(N'dbo." + TABLE + "', N'U')") is int; }
            catch { return false; }
        }

        // ───────────────────────────── state (the button) ─────────────────────────────

        /// <summary>
        /// Can the contract be renewed now? Yes when it has expired (its expiry date is past, or the
        /// expiry auto-retire set it inactive), OR when any of its machines' rental meters has run its N
        /// months by the current month: n &gt;= N, counted the way the invoice counts (in advance one month
        /// ahead). The second matters because the migration gave contracts that Master Accounting still
        /// billed after their expiry a provisional expiry (the original one is in the Note): they are not
        /// "expired" here, but their rental term is over -- CSSI 00003208 is one.
        /// </summary>
        public static RenewalState State(DBSetting db, long contractKey, DateTime today)
        {
            RenewalState st = new RenewalState();
            if (db == null || contractKey <= 0) return st;
            DataTable c = db.GetDataTable(
                "SELECT ServiceStartDate, ServiceExpiryDate, ISNULL(Inactive,'N') AS Inactive, ISNULL(InactiveReason,'') AS InactiveReason, " +
                "ISNULL(RentalBasis,'A') AS RentalBasis FROM dbo.zSCP2_Contract WHERE ContractKey = " + contractKey, false);
            if (c.Rows.Count == 0) return st;
            DataRow h = c.Rows[0];
            DateTime? exp = Dt(h["ServiceExpiryDate"]);
            bool auto = S(h["Inactive"]) == "Y" && string.Equals(S(h["InactiveReason"]).Trim(), AUTO_EXPIRED_REASON, StringComparison.OrdinalIgnoreCase);
            if (exp.HasValue && exp.Value < today.Date) st.Reasons.Add("the contract expired on " + D(exp));
            else if (auto) st.Reasons.Add("the contract was set inactive as expired");
            char basis = S(h["RentalBasis"]).Trim().ToUpperInvariant() == "P" ? 'P' : 'A';

            DataTable m = db.GetDataTable(
                "SELECT i.ServiceItemNo, ISNULL(i.Inactive,'N') AS ItemInactive, m.MeterTypeCode, ISNULL(m.MeterRole,'') AS MeterRole, " +
                "ISNULL(m.MinimumCharges,0) AS MinCharges, ISNULL(m.RentalMonths,0) AS RentalMonths, m.RentalStartDate, " +
                "COALESCE(i.ServiceStartDate, c.ServiceStartDate) AS EffStart, COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) AS EffExpiry, " +
                "ISNULL(mt.IsFlatCharge,'N') AS IsFlatCharge, ISNULL(mt.IsRentalWaive,'N') AS IsRentalWaive " +
                "FROM dbo.zSCP2_ItemMeter m JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey " +
                "JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.zSCP_MeterType mt ON mt.MeterTypeCode = m.MeterTypeCode " +
                "WHERE i.ContractKey = " + contractKey + " ORDER BY i.Pos, i.ItemKey, m.ItemMeterKey", false);
            foreach (DataRow r in m.Rows)
            {
                if (S(r["ItemInactive"]) == "Y") continue;
                if (!IsRentalMeter(S(r["MeterRole"]), S(r["MeterTypeCode"]), S(r["IsFlatCharge"]) == "Y",
                                   S(r["IsRentalWaive"]) == "Y", Dec(r["MinCharges"]))) continue;
                // the same start and N the invoice uses (ScpBillingRows.Load)
                DateTime? start = Dt(r["RentalStartDate"]) ?? Dt(r["EffStart"]);
                int n = Int(r["RentalMonths"]);
                if (n <= 0) n = ScpStrategy.TermMonths(r["EffStart"], r["EffExpiry"]);
                if (!start.HasValue || n <= 0) continue;
                int k = ScpStrategy.RentalPeriodN(start.Value, basis, today.Year, today.Month);
                if (k >= n)
                    st.Reasons.Add(S(r["ServiceItemNo"]) + " " + S(r["MeterTypeCode"]) + ": rental month " + k + " of " + n +
                                   " (" + MonthLabel(Period(new DateTime(start.Value.Year, start.Value.Month, 1).AddMonths(k - 1))) +
                                   (basis == 'P' ? ", billed in advance" : "") + ")");
            }
            st.CanRenew = st.Reasons.Count > 0;
            try
            {
                if (TableExists(db))
                    st.HasHistory = Int(db.ExecuteScalar("SELECT COUNT(*) FROM dbo." + TABLE + " WHERE ContractKey = " + contractKey)) > 0;
            }
            catch { }
            return st;
        }

        // ───────────────────────────── load ─────────────────────────────

        /// <summary>The contract as it is now, a line per rental meter (and per machine with none),
        /// and the defaults: same type / price / N, the start the next invoice pays for (never inside a
        /// month already paid), expiry = start + N months - 1 day.</summary>
        public static RenewalRequest Load(DBSetting db, long contractKey, DateTime today)
        {
            RenewalRequest q = new RenewalRequest();
            DataTable c = db.GetDataTable(
                "SELECT c.ContractKey, c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, c.ServiceStartDate, " +
                "c.ServiceExpiryDate, ISNULL(c.ReferenceNo,'') AS ReferenceNo, ISNULL(c.Inactive,'N') AS Inactive, c.InactiveDate, " +
                "ISNULL(c.InactiveReason,'') AS InactiveReason, ISNULL(c.RentalBasis,'A') AS RentalBasis, ISNULL(c.Note,'') AS Note " +
                "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode WHERE c.ContractKey = " + contractKey, false);
            if (c.Rows.Count == 0) return null;
            DataRow h = c.Rows[0];
            q.ContractKey = contractKey;
            q.ContractNo = S(h["ContractNo"]);
            q.DebtorCode = S(h["DebtorCode"]);
            q.DebtorName = S(h["DebtorName"]);
            q.ContractStart = Dt(h["ServiceStartDate"]);
            q.OldExpiry = Dt(h["ServiceExpiryDate"]);
            q.OldRefNo = S(h["ReferenceNo"]);
            q.Inactive = S(h["Inactive"]) == "Y";
            q.InactiveDate = Dt(h["InactiveDate"]);
            q.InactiveReason = S(h["InactiveReason"]);
            q.RentalBasis = S(h["RentalBasis"]).Trim().ToUpperInvariant() == "P" ? 'P' : 'A';
            q.Note = S(h["Note"]);
            q.LastHandledPeriod = LastHandledPeriod(db, contractKey);

            // each meter's last invoiced period and the invoice that billed it
            Dictionary<long, int> lastP = new Dictionary<long, int>();
            Dictionary<long, string> lastDoc = new Dictionary<long, string>();
            foreach (DataRow r in db.GetDataTable(
                "SELECT x.ItemMeterKey, x.P, x.DocNo FROM (SELECT e.ItemMeterKey, e.PeriodYear * 100 + e.PeriodMonth AS P, " +
                "ISNULL(e.InvoicedDocNo,'') AS DocNo, ROW_NUMBER() OVER (PARTITION BY e.ItemMeterKey ORDER BY e.PeriodYear DESC, e.PeriodMonth DESC) AS rn " +
                "FROM dbo.zSCP2_MeterEntry e JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey " +
                "JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE i.ContractKey = " + contractKey +
                " AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '')) x WHERE x.rn = 1", false).Rows)
            {
                lastP[Convert.ToInt64(r["ItemMeterKey"])] = Int(r["P"]);
                lastDoc[Convert.ToInt64(r["ItemMeterKey"])] = S(r["DocNo"]);
            }

            // Replace Machine (27/11): a machine that was replaced is history -- it is not renewed (and not listed); the
            // machine that replaced it carries on its rental, so what the old one was billed counts as billed.
            HashSet<long> replacedOld = new HashSet<long>();
            Dictionary<long, int> predP = new Dictionary<long, int>();
            Dictionary<long, string> predDoc = new Dictionary<long, string>();
            foreach (MachineReplaceLink l in ScpMachineReplace.Links(db, contractKey))
            {
                if (l.OldContractKey == contractKey && l.OldItemKey > 0) replacedOld.Add(l.OldItemKey);
                if (l.NewContractKey != contractKey || l.OldItemKey <= 0) continue;
                string doc;
                int pp = ScpMachineReplace.LastRentalBilledPeriod(db, l.OldItemKey, out doc);   // what its RENTAL is paid up to
                if (pp > 0) { predP[l.NewItemKey] = pp; predDoc[l.NewItemKey] = doc; }
            }

            DataTable t = db.GetDataTable(
                "SELECT i.ItemKey, i.ServiceItemNo, ISNULL(i.SerialNumber,'') AS SerialNumber, ISNULL(i.Description,'') AS ItemDesc, " +
                "ISNULL(i.Inactive,'N') AS ItemInactive, ISNULL(i.IsGroupItem,'N') AS IsGroupItem, i.ServiceExpiryDate AS ItemExpiry, " +
                "ISNULL(i.ReferenceNo,'') AS ItemRefNo, m.ItemMeterKey, ISNULL(m.MeterTypeCode,'') AS MeterTypeCode, ISNULL(m.MeterRole,'') AS MeterRole, " +
                "ISNULL(m.ChargesRate,0) AS Rate, ISNULL(m.MinimumCharges,0) AS MinCharges, ISNULL(m.RentalMonths,0) AS RentalMonths, " +
                "m.RentalStartDate, ISNULL(m.FOCQty,0) AS FOCQty, ISNULL(m.MachineSerialNo,'') AS MachineSerialNo, " +
                "ISNULL(m.Description,'') AS MeterDesc, ISNULL(mt.Description,'') AS TypeDesc, ISNULL(mt.IsFlatCharge,'N') AS IsFlatCharge, " +
                "ISNULL(mt.IsRentalWaive,'N') AS IsRentalWaive, COALESCE(i.ServiceStartDate, c.ServiceStartDate) AS EffStart, " +
                "COALESCE(i.ServiceExpiryDate, c.ServiceExpiryDate) AS EffExpiry " +
                "FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.zSCP2_ItemMeter m ON m.ItemKey = i.ItemKey " +
                "LEFT JOIN dbo.zSCP_MeterType mt ON mt.MeterTypeCode = m.MeterTypeCode " +
                "WHERE i.ContractKey = " + contractKey + " ORDER BY i.Pos, i.ItemKey, m.ItemMeterKey", false);

            // per machine: its rental meters, and whether it has a waive meter
            List<long> order = new List<long>();
            Dictionary<long, List<DataRow>> rentals = new Dictionary<long, List<DataRow>>();
            Dictionary<long, DataRow> firstRow = new Dictionary<long, DataRow>();
            Dictionary<long, bool> waive = new Dictionary<long, bool>();
            Dictionary<long, decimal> waiveAmt = new Dictionary<long, decimal>();
            foreach (DataRow r in t.Rows)
            {
                long ik = Convert.ToInt64(r["ItemKey"]);
                if (!firstRow.ContainsKey(ik)) { firstRow[ik] = r; order.Add(ik); rentals[ik] = new List<DataRow>(); waive[ik] = false; waiveAmt[ik] = 0m; }
                if (r["ItemMeterKey"] == DBNull.Value) continue;
                bool flatType = S(r["IsFlatCharge"]) == "Y", waiveType = S(r["IsRentalWaive"]) == "Y";
                if (ScpStrategy.IsWaiveRole(S(r["MeterRole"]), waiveType))
                {
                    waive[ik] = true;
                    waiveAmt[ik] += Math.Max(Dec(r["Rate"]), Dec(r["MinCharges"]));
                }
                if (IsRentalMeter(S(r["MeterRole"]), S(r["MeterTypeCode"]), flatType, waiveType, Dec(r["MinCharges"])))
                    rentals[ik].Add(r);
            }

            foreach (long ik in order)
            {
                if (replacedOld.Contains(ik)) continue;
                DataRow fr = firstRow[ik];
                q.ItemOwnExpiry[ik] = Dt(fr["ItemExpiry"]);
                bool group = S(fr["IsGroupItem"]) == "Y";
                if (rentals[ik].Count == 0)
                {
                    if (group) continue;   // the invisible group "machine" is not a machine
                    RenewalLine x = NewLine(fr, waive[ik]);
                    x.WaiveAmount = waiveAmt[ik];
                    q.Lines.Add(x);
                    continue;
                }
                foreach (DataRow r in rentals[ik])
                {
                    RenewalLine x = NewLine(fr, waive[ik]);
                    x.WaiveAmount = waiveAmt[ik];
                    x.ItemMeterKey = Convert.ToInt64(r["ItemMeterKey"]);
                    x.MeterRole = S(r["MeterRole"]);
                    x.MachineSerialNo = S(r["MachineSerialNo"]);
                    x.OldMeterType = S(r["MeterTypeCode"]);
                    x.OldMeterTypeName = S(r["TypeDesc"]);
                    x.OldDescription = S(r["MeterDesc"]);
                    x.OldRate = Dec(r["Rate"]);
                    x.OldMinCharges = Dec(r["MinCharges"]);
                    x.OldMonths = Int(r["RentalMonths"]);
                    x.StoredMonths = x.OldMonths;
                    x.StoredStart = Dt(r["RentalStartDate"]);
                    // the same start the invoice counts from when the meter has none of its own
                    x.OldStart = Dt(r["RentalStartDate"]) ?? Dt(r["EffStart"]);
                    if (x.OldMonths <= 0) x.OldMonths = ScpStrategy.TermMonths(r["EffStart"], r["EffExpiry"]);
                    x.FreeMonthsLeft = Dec(r["FOCQty"]);
                    int p;
                    if (lastP.TryGetValue(x.ItemMeterKey, out p))
                    {
                        x.LastBilledPeriod = p;
                        x.LastBilledDocNo = lastDoc[x.ItemMeterKey];
                        x.PaidUpTo = q.RentalBasis == 'P' ? PeriodAdd(p, 1) : p;
                    }
                    else if (predP.TryGetValue(ik, out p))
                    {
                        // not billed itself yet: the machine it replaced was, up to its last month
                        x.LastBilledPeriod = p;
                        x.LastBilledDocNo = predDoc[ik];
                        x.PaidUpTo = q.RentalBasis == 'P' ? PeriodAdd(p, 1) : p;
                    }
                    x.Tick = !x.ItemInactive;
                    q.Lines.Add(x);
                }
            }

            int ny, nm;
            NextInvoicePeriod(q, today, out ny, out nm);
            q.PreviewYear = ny; q.PreviewMonth = nm;
            FillDefaults(q, ny, nm);
            return q;
        }

        private static RenewalLine NewLine(DataRow fr, bool hasWaive)
        {
            RenewalLine x = new RenewalLine();
            x.ItemKey = Convert.ToInt64(fr["ItemKey"]);
            x.ServiceItemNo = S(fr["ServiceItemNo"]);
            x.SerialNumber = S(fr["SerialNumber"]);
            x.ItemDesc = S(fr["ItemDesc"]);
            x.ItemInactive = S(fr["ItemInactive"]) == "Y";
            x.IsGroupItem = S(fr["IsGroupItem"]) == "Y";
            x.ItemExpiry = Dt(fr["ItemExpiry"]);
            x.ItemRefNo = S(fr["ItemRefNo"]);
            x.HasWaiveMeter = hasWaive;
            return x;
        }

        /// <summary>yyyymm of the contract's last handled period: any of its meters invoiced (or stamped
        /// no-charge), or a month deliberately skipped. 0 = none.</summary>
        public static int LastHandledPeriod(DBSetting db, long contractKey)
        {
            int p = Int(db.ExecuteScalar(
                "SELECT ISNULL(MAX(e.PeriodYear * 100 + e.PeriodMonth), 0) FROM dbo.zSCP2_MeterEntry e " +
                "JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = e.ItemMeterKey JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey " +
                "WHERE i.ContractKey = " + contractKey + " AND (e.InvoicedDocKey IS NOT NULL OR ISNULL(e.InvoicedDocNo,'') <> '')"));
            try
            {
                int s = Int(db.ExecuteScalar(
                    "SELECT ISNULL(MAX(PeriodYear * 100 + PeriodMonth), 0) FROM dbo.zSCP2_ContractPeriodSkip " +
                    "WHERE ContractKey = " + contractKey + " AND UndoneAt IS NULL"));
                if (s > p) p = s;
            }
            catch { }   // a book without the skip table
            return p;
        }

        /// <summary>The period the contract's next invoice bills: the month after its last handled one,
        /// or the current month when the plug-in has not billed it yet.</summary>
        public static void NextInvoicePeriod(RenewalRequest q, DateTime today, out int year, out int month)
        {
            int p = q != null && q.LastHandledPeriod > 0 ? PeriodAdd(q.LastHandledPeriod, 1) : Period(today);
            year = p / 100; month = p % 100;
        }

        /// <summary>The defaults for the given next invoice: the same type / price / N; the start is the
        /// rental month that invoice pays for (that month with the copies, the month after in advance),
        /// never inside a month already paid and never before the old term is over; the expiry is the
        /// latest new term's last day.</summary>
        public static void FillDefaults(RenewalRequest q, int nextYear, int nextMonth)
        {
            int next = nextYear * 100 + nextMonth;
            int first = q.RentalBasis == 'P' ? PeriodAdd(next, 1) : next;
            DateTime? latest = null;
            foreach (RenewalLine x in q.Lines)
            {
                if (!x.HasRental) continue;
                x.NewMeterType = x.OldMeterType;
                x.NewPrice = x.OldPrice;
                x.NewMonths = x.OldMonths > 0 ? x.OldMonths : 12;
                int s = first;
                if (x.PaidUpTo > 0 && PeriodAdd(x.PaidUpTo, 1) > s) s = PeriodAdd(x.PaidUpTo, 1);
                if (x.OldStart.HasValue && x.OldMonths > 0)
                {
                    int afterOld = PeriodAdd(Period(x.OldStart.Value), x.OldMonths);
                    if (afterOld > s) s = afterOld;
                }
                x.NewStart = FirstOf(s);
                if (x.Tick && (!latest.HasValue || x.NewEnd.Value > latest.Value)) latest = x.NewEnd;
            }
            q.NewExpiry = latest ?? q.OldExpiry;
        }

        /// <summary>The latest last day of the ticked new terms -- the default contract expiry.</summary>
        public static DateTime? DefaultExpiry(RenewalRequest q)
        {
            DateTime? latest = null;
            foreach (RenewalLine x in q.Lines)
                if (x.Tick && x.HasRental && x.NewEnd.HasValue && (!latest.HasValue || x.NewEnd.Value > latest.Value)) latest = x.NewEnd;
            return latest;
        }

        /// <summary>"RA_36" renewed for 60 months suggests "RA_60" when that type exists: the old book
        /// names its rental types by their N. Anything else is left as it is.</summary>
        public static string SuggestMeterType(DBSetting db, string current, int newMonths)
        {
            string cur = (current ?? "").Trim();
            if (newMonths <= 0 || cur.Length == 0) return cur;
            int us = cur.LastIndexOf('_');
            int n;
            if (us <= 0 || !int.TryParse(cur.Substring(us + 1), NumberStyles.None, CultureInfo.InvariantCulture, out n)) return cur;
            string cand = cur.Substring(0, us + 1) + newMonths.ToString(CultureInfo.InvariantCulture);
            if (cand.Equals(cur, StringComparison.OrdinalIgnoreCase)) return cur;
            object o = db.ExecuteScalar("SELECT MeterTypeCode FROM dbo.zSCP_MeterType WHERE MeterTypeCode = ? AND ISNULL(Inactive,'N') = 'N'", cand);
            return o == null || o == DBNull.Value ? cur : Convert.ToString(o);
        }

        /// <summary>The active rental meter types, for the dialog's picker.</summary>
        public static DataTable RentalMeterTypes(DBSetting db)
        {
            DataTable t = db.GetDataTable(
                "SELECT mt.MeterTypeCode, ISNULL(mt.Description,'') AS Description, " +
                "ISNULL(NULLIF(mt.ACItemCode,''), ISNULL(mt.StockCode,'')) AS ItemCode " +
                "FROM dbo.zSCP_MeterType mt WHERE ISNULL(mt.Inactive,'N') = 'N' AND ISNULL(mt.IsFlatCharge,'N') = 'Y' " +
                "AND ISNULL(mt.IsRentalWaive,'N') <> 'Y' ORDER BY mt.MeterTypeCode", false);
            List<DataRow> drop = new List<DataRow>();
            foreach (DataRow r in t.Rows)
                if (!IsRentalTypeCode(S(r["MeterTypeCode"]))) drop.Add(r);
            foreach (DataRow r in drop) t.Rows.Remove(r);
            return t;
        }

        /// <summary>A meter type a rental can be renewed onto: its code reads as a rental (RA..., ...RENTAL)
        /// -- the rental-separate invoice and the free-rent / waive passes recognise a rental by its code
        /// too (ScpStrategy.IsRentalMeterCode) -- and it is not a committed minimum (MIN... / COMMIT...).</summary>
        public static bool IsRentalTypeCode(string code)
        {
            string c = (code ?? "").Trim().ToUpperInvariant();
            if (c.StartsWith("MIN") || c.StartsWith("COMMIT")) return false;
            return ScpStrategy.IsRentalMeterCode(c);
        }

        // ───────────────────────────── check ─────────────────────────────

        private sealed class TypeInfo
        {
            public string Code = "", Description = "", ItemCode = "";
            public bool Exists, Inactive, Flat, RentalWaive, ItemExists;
            public decimal UsageDivisor;
            public string Rounding = "R";
        }

        private static TypeInfo ReadType(DBSetting db, string code)
        {
            TypeInfo ti = new TypeInfo();
            ti.Code = (code ?? "").Trim();
            if (ti.Code.Length == 0) return ti;
            DataTable t = db.GetDataTable(
                "SELECT mt.MeterTypeCode, ISNULL(mt.Description,'') AS Description, ISNULL(mt.Inactive,'N') AS Inactive, " +
                "ISNULL(mt.IsFlatCharge,'N') AS IsFlatCharge, ISNULL(mt.IsRentalWaive,'N') AS IsRentalWaive, " +
                "ISNULL(NULLIF(mt.ACItemCode,''), ISNULL(mt.StockCode,'')) AS ItemCode, " +
                "CASE WHEN EXISTS (SELECT 1 FROM dbo.Item it WHERE it.ItemCode = ISNULL(NULLIF(mt.ACItemCode,''), ISNULL(mt.StockCode,''))) THEN 1 ELSE 0 END AS ItemExists " +
                "FROM dbo.zSCP_MeterType mt WHERE mt.MeterTypeCode = N'" + ti.Code.Replace("'", "''") + "'", false);
            if (t.Rows.Count == 0) return ti;
            DataRow r = t.Rows[0];
            ti.Exists = true;
            ti.Code = S(r["MeterTypeCode"]);
            ti.Description = S(r["Description"]);
            ti.Inactive = S(r["Inactive"]) == "Y";
            ti.Flat = S(r["IsFlatCharge"]) == "Y";
            ti.RentalWaive = S(r["IsRentalWaive"]) == "Y";
            ti.ItemCode = S(r["ItemCode"]).Trim();
            ti.ItemExists = Int(r["ItemExists"]) == 1;
            try
            {
                DataTable u = db.GetDataTable("SELECT ISNULL(UsageDivisor,0) AS D, ISNULL(UsageDivisorRounding,'R') AS R FROM dbo.zSCP_MeterType " +
                                              "WHERE MeterTypeCode = N'" + ti.Code.Replace("'", "''") + "'", false);
                if (u.Rows.Count > 0) { ti.UsageDivisor = Dec(u.Rows[0]["D"]); ti.Rounding = S(u.Rows[0]["R"]); }
            }
            catch { }   // a book before 1.5.0.17
            return ti;
        }

        /// <summary>
        /// Everything that must hold before the renewal is saved (errors), what the user should know
        /// (warnings), and -- when there are no errors -- what the invoice for the preview month will
        /// print for each renewed meter, worked out by the billing code itself (<see cref="Preview"/>).
        /// <list type="bullet">
        /// <item>a line is ticked; the new expiry is set and not before any new start;</item>
        /// <item>per ticked rental meter: the new type exists, is active, is a rental type and has an
        /// invoice item; price &gt; 0; 1 &lt;= N &lt;= 600; a start; the machine has no other meter of the
        /// new type;</item>
        /// <item><b>no overlap with months already billed</b>: the start must come after the last
        /// rental month the meter's stamps paid for -- the stamped period itself with the month's copies,
        /// the month AFTER it when the rental is billed in advance, because that invoice already paid
        /// next month.</item>
        /// </list>
        /// </summary>
        public static RenewalCheck Check(DBSetting db, RenewalRequest q)
        {
            return Check(db, q, true);
        }

        public static RenewalCheck Check(DBSetting db, RenewalRequest q, bool withPreview)
        {
            RenewalCheck ck = new RenewalCheck();
            if (q == null || q.ContractKey <= 0) { ck.Errors.Add("No contract."); return ck; }
            if (!TableExists(db)) ck.Errors.Add("This book has no " + TABLE + " table yet: the plug-in's migrations have not run.");
            int ticked = 0, tickedRental = 0;
            foreach (RenewalLine x in q.Lines) if (x.Tick) { ticked++; if (x.HasRental) tickedRental++; }
            if (ticked == 0) ck.Errors.Add("Tick at least one machine to renew.");
            if (!q.NewExpiry.HasValue) ck.Errors.Add("Give the contract's new expiry date.");
            if ((q.Remark ?? "").Length > MAX_REMARK) ck.Errors.Add("The remark is longer than " + MAX_REMARK + " characters.");
            if ((q.NewRefNo ?? "").Trim().Length > MAX_REFNO) ck.Errors.Add("The Ref No is longer than " + MAX_REFNO + " characters.");
            if (q.NewExpiry.HasValue && q.OldExpiry.HasValue && q.NewExpiry.Value < q.OldExpiry.Value)
                ck.Warnings.Add("The new expiry " + D(q.NewExpiry) + " is EARLIER than the current one (" + D(q.OldExpiry) + ").");
            // the expiry auto-retire (ScpMigrations_Cls, every plug-in load) would set it inactive again at once
            if (q.NewExpiry.HasValue && q.NewExpiry.Value < new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1))
                ck.Errors.Add("The new expiry " + D(q.NewExpiry) + " is already over: the plug-in would set the contract inactive again as expired.");

            int pv = q.PreviewYear > 0 ? q.PreviewYear * 100 + q.PreviewMonth : 0;
            // the period the contract's next invoice bills: after its last handled one, else the preview's
            int nextInv = q.LastHandledPeriod > 0 ? PeriodAdd(q.LastHandledPeriod, 1) : (pv > 0 ? pv : Period(DateTime.Today));
            ScpLineTax tax = null;
            try { tax = ScpLineTax.ForDebtor(db, q.DebtorCode); } catch { }
            bool anyStamp = false;
            // the contract's "first N months rent free" rules: they count from the rental START (ScpInvoiceJobs.ApplyRentalFreeN)
            List<StrategyRule> freeRules = new List<StrategyRule>();
            try
            {
                foreach (StrategyRule rule in ScpStrategy.LoadContractRules(db, q.ContractKey))
                    if (rule.Kind == ScpStrategy.TYPE_RENTAL_FREE_N && rule.FreeMonths > 0) freeRules.Add(rule);
            }
            catch { }   // a book without the rule table
            Dictionary<string, string> newTypeOfMachine = new Dictionary<string, string>();

            foreach (RenewalLine x in q.Lines)
            {
                if (!x.Tick) continue;
                string who = x.ServiceItemNo + (x.HasRental ? " " + x.OldMeterType : "");
                if (x.ItemInactive) ck.Warnings.Add(who + ": the machine is inactive -- it is not billed until it is active again.");
                if (x.ItemExpiry.HasValue && q.NewExpiry.HasValue && x.ItemExpiry.Value > q.NewExpiry.Value)
                    ck.Warnings.Add(x.ServiceItemNo + ": its own expiry " + D(x.ItemExpiry) + " is LATER than the contract's new one; ticked, it is set to " + D(q.NewExpiry) + ".");
                if (!x.HasRental)
                {
                    if (!x.ItemExpiry.HasValue)
                        ck.Warnings.Add(x.ServiceItemNo + ": has no rental and no expiry of its own -- it follows the contract's expiry anyway.");
                    continue;
                }
                if (x.LastBilledPeriod > 0) anyStamp = true;
                TypeInfo ti = ReadType(db, x.NewMeterType);
                if (ti.Code.Length == 0) ck.Errors.Add(who + ": choose the new meter type.");
                else if (!ti.Exists) ck.Errors.Add(who + ": meter type " + ti.Code + " does not exist.");
                else
                {
                    if (ti.Inactive) ck.Errors.Add(who + ": meter type " + ti.Code + " is inactive.");
                    if (!ti.Flat || ti.RentalWaive || !ScpStrategy.IsRentalRole(x.MeterRole, ti.Code) || !IsRentalTypeCode(ti.Code))
                        ck.Errors.Add(who + ": meter type " + ti.Code + " is not a rental type (flat charge, a rental code such as RA_60; not a waive or a minimum).");
                    if (ti.ItemCode.Length == 0) ck.Errors.Add(who + ": meter type " + ti.Code + " has no invoice item (Stock / AC Item Code).");
                    else if (!ti.ItemExists) ck.Errors.Add(who + ": the invoice item " + ti.ItemCode + " of meter type " + ti.Code + " is not in the book.");
                    string mkey = x.ItemKey + "|" + (x.MachineSerialNo ?? "") + "|" + ti.Code.ToUpperInvariant();
                    if (newTypeOfMachine.ContainsKey(mkey))
                        ck.Errors.Add(who + ": another rental meter of this machine is renewed onto " + ti.Code + " too -- one machine cannot have two " + ti.Code + " meters.");
                    else newTypeOfMachine[mkey] = x.ServiceItemNo;
                    if (!ti.Code.Equals(x.OldMeterType, StringComparison.OrdinalIgnoreCase))
                    {
                        object dup = db.ExecuteScalar(
                            "SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + x.ItemKey + " AND ItemMeterKey <> " + x.ItemMeterKey +
                            " AND MeterTypeCode = N'" + ti.Code.Replace("'", "''") + "' AND ISNULL(MachineSerialNo,'') = N'" + (x.MachineSerialNo ?? "").Replace("'", "''") + "'");
                        if (Int(dup) > 0) ck.Errors.Add(who + ": the machine already has a " + ti.Code + " meter -- renew that one, or remove it first.");
                    }
                    // the tax the new item gets on this customer's invoice
                    if (tax != null && ti.ItemCode.Length > 0)
                    {
                        string oldItem = ReadType(db, x.OldMeterType).ItemCode;
                        string tOld = oldItem.Length > 0 ? tax.CodeFor(oldItem) : "", tNew = tax.CodeFor(ti.ItemCode);
                        if (!string.Equals(tOld, tNew, StringComparison.OrdinalIgnoreCase))
                            ck.Warnings.Add(who + ": the rental's tax code changes from " + (tOld.Length > 0 ? tOld : "(none)") + " (" + oldItem + ") to " +
                                            (tNew.Length > 0 ? tNew : "(none)") + " (" + ti.ItemCode + ") for " + q.DebtorCode +
                                            " -- give the customer a Tax Exemption row for " + ti.ItemCode + " if it should stay.");
                    }
                }
                if (x.NewPrice <= 0m) ck.Errors.Add(who + ": the new price must be more than 0.");
                if (x.NewMonths < 1 || x.NewMonths > MAX_MONTHS) ck.Errors.Add(who + ": N (months) must be 1 to " + MAX_MONTHS + ".");
                if (!x.NewStart.HasValue) { ck.Errors.Add(who + ": give the new rental start."); continue; }
                if (x.NewStart.Value.Day != 1)
                    ck.Warnings.Add(who + ": the new start " + D(x.NewStart) + " is not the 1st -- rental months are counted by calendar month, so " +
                                    MonthLabel(Period(x.NewStart.Value)) + " is month 1.");
                int s = Period(x.NewStart.Value);
                if (q.NewExpiry.HasValue && q.NewExpiry.Value < x.NewStart.Value)
                    ck.Errors.Add(who + ": the contract's new expiry " + D(q.NewExpiry) + " is before the new rental start " + D(x.NewStart) + ".");

                // overlap with what is already billed -- a prepaid invoice paid for the month after its own
                if (x.PaidUpTo > 0 && s <= x.PaidUpTo)
                    ck.Errors.Add(who + ": the rental for " + MonthLabel(x.PaidUpTo) + " is already billed (" +
                        (x.LastBilledDocNo.Length > 0 ? x.LastBilledDocNo : "stamp") + ", period " + MonthLabel(x.LastBilledPeriod) +
                        (q.RentalBasis == 'P' ? ", billed in advance: it paid " + MonthLabel(x.PaidUpTo) : "") +
                        "). A new term starting " + MonthLabel(s) + " would bill those months again or count from inside them. " +
                        "Start it in " + MonthLabel(PeriodAdd(x.PaidUpTo, 1)) + " or later.");
                else
                {
                    // months between what is paid and the new start. In advance they are billed by NEITHER term once the
                    // meter carries the new start (its rows before the start are dropped); with no plug-in bill yet, the
                    // months before the next invoice's are taken as billed elsewhere (Master Accounting). With the copies
                    // they bill the new price, printed (1/N) -- said for a stamped meter here, else by the warning below.
                    int from = x.PaidUpTo > 0 ? PeriodAdd(x.PaidUpTo, 1) : (q.RentalBasis == 'P' ? PeriodAdd(nextInv, 1) : 0);
                    if (from > 0 && s > from)
                        ck.Warnings.Add(who + ": " + (x.PaidUpTo > 0 ? "the old term's bills paid up to " + MonthLabel(x.PaidUpTo)
                                                                     : "the next invoice (" + MonthLabel(nextInv) + ") pays " + MonthLabel(from)) +
                            "; the new term starts " + MonthLabel(s) + ", so " + MonthLabel(from) + (from == PeriodAdd(s, -1) ? "" : " - " + MonthLabel(PeriodAdd(s, -1))) +
                            (q.RentalBasis == 'P'
                                ? " will NOT be billed by either term (the meter has one set of terms). Renew after the invoice that bills the old term's last month, or start the new term in " + MonthLabel(from) + "."
                                : " will be billed at the NEW price, each printed (1/" + x.NewMonths + ")."));
                }
                // a month of the NEW term whose invoice is already made: in advance, rental month m is paid by the
                // invoice of period m-1; with the copies, by the invoice of period m. A start after what was paid
                // but no later than that leaves months nobody bills (the bill that should have carried them is out).
                int lostTo = q.RentalBasis == 'P' ? nextInv : PeriodAdd(nextInv, -1);
                if (s > x.PaidUpTo && s <= lostTo)
                    ck.Warnings.Add(who + ": rental month(s) " + MonthLabel(s) + (s == lostTo ? "" : " - " + MonthLabel(lostTo)) +
                        " of the new term will NEVER be billed: " + (q.RentalBasis == 'P'
                            ? "billed in advance, each month belongs on the invoice of the month before, and the next invoice is " + MonthLabel(nextInv) + " (it pays " + MonthLabel(PeriodAdd(nextInv, 1)) + ")"
                            : "the invoices for those months are already made") +
                        ". Start the term in " + MonthLabel(PeriodAdd(lostTo, 1)) + " so every month of it is billed.");
                // a new term that begins while the old one still has months to run
                if (x.OldStart.HasValue && x.OldMonths > 0)
                {
                    int oldLast = PeriodAdd(Period(x.OldStart.Value), x.OldMonths - 1);
                    if (s <= oldLast)
                        ck.Warnings.Add(who + ": the old term runs to " + MonthLabel(oldLast) + " (month " + x.OldMonths + " of " + x.OldMonths + "); starting the new one in " +
                                        MonthLabel(s) + " bills " + MonthLabel(s) + (s == oldLast ? "" : " - " + MonthLabel(oldLast)) + " at the NEW terms.");
                }
                // "first N months free" counts from the rental start: the new term would get them again
                foreach (StrategyRule rule in freeRules)
                    if ((rule.ServiceItemKeys.Count == 0 || rule.ServiceItemKeys.Contains(x.ItemKey)) && !x.HasWaiveMeter)
                        ck.Warnings.Add(who + ": the contract's rule RENTAL-FREE-N (first " + rule.FreeMonths + " month(s) free) counts from the rental start, so " +
                                        MonthLabel(s) + (rule.FreeMonths > 1 ? " - " + MonthLabel(PeriodAdd(s, rule.FreeMonths - 1)) : "") +
                                        " of the NEW term will be FREE again. Change or delete the rule (Strategy tab) if the renewal has no free months.");
                // with the month's copies the rental bills every month: an invoice before the start would
                // already bill the new price, and print (1/N) twice
                if (q.RentalBasis != 'P' && pv > 0 && pv < s && (x.PaidUpTo == 0 || x.PaidUpTo < pv))
                    ck.Warnings.Add(who + ": the contract bills its rental with the month's copies, so the " + MonthLabel(pv) +
                        " invoice (before the new start " + MonthLabel(s) + ") already bills the new price and prints (1/" + x.NewMonths + ").");
                if (q.NewExpiry.HasValue && x.NewEnd.HasValue && q.NewExpiry.Value.Date != x.NewEnd.Value.Date)
                    ck.Warnings.Add(who + ": the new term ends " + D(x.NewEnd) + " but the contract expires " + D(q.NewExpiry) +
                        (q.NewExpiry.Value < x.NewEnd.Value ? " -- the last months of the term will not be billed." : " -- after month " + x.NewMonths + " the rental goes on billing as " + x.NewMonths + "/" + x.NewMonths + "."));
                if (x.FreeMonthsLeft > 0m)
                    ck.Warnings.Add(who + ": " + x.FreeMonthsLeft.ToString("0.##", CultureInfo.InvariantCulture) + " free rental month(s) are still on the meter; they carry over to the new term.");
                if (x.HasWaiveMeter)
                    ck.Warnings.Add(x.ServiceItemNo + ": has a rental waive meter giving back " + Money(x.WaiveAmount) + " a month when it fires; the renewal does not change it" +
                                    (x.WaiveAmount != x.NewPrice ? " -- against the new rent of " + Money(x.NewPrice) + " that nets " + Money(x.NewPrice - x.WaiveAmount) +
                                     ". Change the waive meter's amount on the machine if it should give back the whole new rent." : "."));
            }
            // machines NOT ticked: what the renewal does to them anyway
            HashSet<long> tickedItems = new HashSet<long>();
            foreach (RenewalLine x in q.Lines) if (x.Tick) tickedItems.Add(x.ItemKey);
            HashSet<long> warnedItems = new HashSet<long>();
            foreach (RenewalLine x in q.Lines)
            {
                if (x.Tick || x.ItemInactive || tickedItems.Contains(x.ItemKey) || !q.NewExpiry.HasValue || !warnedItems.Add(x.ItemKey)) continue;
                if (x.ItemExpiry.HasValue && x.ItemExpiry.Value < q.NewExpiry.Value)
                    ck.Warnings.Add(x.ServiceItemNo + " is NOT ticked: it keeps its own expiry " + D(x.ItemExpiry) + " and stops billing" +
                                    (x.HasRental ? " (rental and copies)" : " its copies") + " after it. Tick it to carry it to " + D(q.NewExpiry) + ".");
                else if (!x.ItemExpiry.HasValue)
                    ck.Warnings.Add(x.ServiceItemNo + " is NOT ticked but follows the contract's expiry, so it goes on billing to " + D(q.NewExpiry) +
                                    (x.HasRental ? " -- its rental at the OLD terms (" + x.OldMeterType + " " + Money(x.OldPrice) + ", then " + x.OldMonths + "/" + x.OldMonths + ")." : "."));
            }
            if (tickedRental > 0 && !anyStamp)
                ck.Warnings.Add("This plug-in has not invoiced these rental meters yet, so the overlap check cannot see bills made before go-live " +
                                "(Master Accounting): make sure the new start is the first month NOT billed there.");
            if (q.Inactive && !q.AutoRetired)
                ck.Warnings.Add("The contract was made inactive by hand (" + (q.InactiveReason ?? "") + "): it stays inactive -- untick Inactive on the contract to bill it.");
            if (!ck.Ok || !withPreview || tickedRental == 0) return ck;

            // what the next invoice prints, by the billing code itself
            int py = q.PreviewYear, pm = q.PreviewMonth;
            if (py <= 0) NextInvoicePeriod(q, DateTime.Today, out py, out pm);
            ck.PreviewYear = py; ck.PreviewMonth = pm;
            try { ck.Preview = Preview(db, q, py, pm, ck.Warnings); }
            catch (Exception ex) { ck.Warnings.Add("The preview could not be worked out: " + ex.Message); }
            return ck;
        }

        // ───────────────────────────── preview ─────────────────────────────

        /// <summary>
        /// What the invoice for (year, month) prints for each ticked rental meter, with the NEW terms --
        /// worked out by the billing code itself: ScpBillingRows.ForContract with the rows changed in
        /// memory before the rental basis is applied (so accrual / prepayment, the counter, the last
        /// month, a machine's own expiry all come out as they will), then ScpInvoiceJobs.Build,
        /// ScpInvoiceLayout.Fold and the invoice's own line text (ScpInvoiceBuilder.ComposeFoldedDescription).
        /// Nothing is saved.
        /// </summary>
        public static List<RenewalPreviewLine> Preview(DBSetting db, RenewalRequest q, int year, int month, List<string> notes)
        {
            List<RenewalPreviewLine> res = new List<RenewalPreviewLine>();
            Dictionary<long, RenewalLine> byMeter = new Dictionary<long, RenewalLine>();
            Dictionary<long, TypeInfo> types = new Dictionary<long, TypeInfo>();
            foreach (RenewalLine x in q.Lines)
                if (x.Tick && x.HasRental && x.NewStart.HasValue) { byMeter[x.ItemMeterKey] = x; types[x.ItemMeterKey] = ReadType(db, x.NewMeterType); }
            if (byMeter.Count == 0) return res;

            // every machine's own expiry after the renewal (null = follows the contract's new one)
            Dictionary<long, DateTime?> own = new Dictionary<long, DateTime?>(q.ItemOwnExpiry);
            foreach (RenewalLine x in q.Lines)
                if (x.Tick && own.ContainsKey(x.ItemKey) && own[x.ItemKey].HasValue) own[x.ItemKey] = q.NewExpiry;
            DateTime first = new DateTime(year, month, 1);

            Action<DataTable> patch = delegate(DataTable t)
            {
                foreach (DataRow r in t.Rows)
                {
                    long ik = Convert.ToInt64(r["ItemKey"]);
                    DateTime? o;
                    if (own.TryGetValue(ik, out o))
                    {
                        // COALESCE(the machine's own expiry, the contract's) -- as ScpBillingRows.Sql, after the renewal
                        DateTime? eff = o.HasValue ? o : q.NewExpiry;
                        if (eff.HasValue) r["EffExpiry"] = eff.Value; else r["EffExpiry"] = DBNull.Value;
                        r["IsExpired"] = eff.HasValue && eff.Value.Date < first;
                    }
                    long mk = Convert.ToInt64(r["ItemMeterKey"]);
                    RenewalLine x;
                    if (!byMeter.TryGetValue(mk, out x)) continue;
                    TypeInfo ti = types[mk];
                    r["MeterType"] = ti.Code;
                    r["MeterTypeName"] = ti.Description;
                    r["ACItemCode"] = ti.ItemCode;
                    r["IsFlat"] = true;
                    r["IsWaive"] = false;
                    if (t.Columns.Contains("UsageDivisor")) r["UsageDivisor"] = ti.UsageDivisor;
                    r["UnitPrice"] = x.NewPrice;
                    r["MinCharges"] = 0m;
                    r["UseMin"] = false;
                    r["RentalStartDate"] = x.NewStart.Value;
                    r["RentalMonths"] = x.NewMonths;
                }
            };

            Dictionary<string, List<decimal[]>> ladders;
            DataTable rows = ScpBillingRows.ForContract(db, q.ContractKey, year, month, null, patch, out ladders);
            List<DataRow> visible = new List<DataRow>();
            Dictionary<long, DataRow> rowOf = new Dictionary<long, DataRow>();
            foreach (DataRow r in rows.Rows)
            {
                r["Sel"] = true;
                visible.Add(r);
                long mk = Convert.ToInt64(r["ItemMeterKey"]);
                if (byMeter.ContainsKey(mk)) rowOf[mk] = r;
            }
            int already; Dictionary<long, string> snaps; string bt, bm;
            Dictionary<string, MeterInvoiceGenerator.InvoiceJob> jobs = ScpInvoiceJobs.Build(
                db, rows, visible, ladders, year, month, ScpBillingRows.GroupingMode(db), out already, out snaps, out bt, out bm);
            if (jobs == null && notes != null)
                notes.Add("The " + MonthLabel(year * 100 + month) + " run would refuse this contract: " + bt + " -- " + bm);

            bool descFromItem = ServiceContractPhotocopier.Data.PumsConfig.GetBool(db,
                ServiceContractPhotocopier.Data.PumsConfig.KEY_INVOICE_DESC_FROM_ITEM,
                ServiceContractPhotocopier.Data.PumsConfig.DEFAULT_INVOICE_DESC_FROM_ITEM);
            Dictionary<string, string> itemDesc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<long> shown = new HashSet<long>();
            if (jobs != null)
            {
                foreach (MeterInvoiceGenerator.InvoiceJob j in jobs.Values)
                {
                    List<MeterBillLine> billable = new List<MeterBillLine>();
                    foreach (MeterBillLine ln in j.Lines)
                        if (ln.Charge > 0m || ln.AlwaysBill || ln.NewMoneyRules || (ln.IsRental && !string.IsNullOrEmpty(ln.StrategyNote)))
                            billable.Add(ln);
                    if (billable.Count == 0) continue;
                    ScpLineTax tax = ScpLineTax.ForDebtor(db, j.DebtorCode);
                    foreach (ScpFoldedLine row in ScpInvoiceLayout.Fold(db, billable))
                    {
                        RenewalLine hit = null;
                        foreach (MeterBillLine m in row.Members)
                            if (byMeter.ContainsKey(m.ItemMeterKey)) { hit = byMeter[m.ItemMeterKey]; shown.Add(m.ItemMeterKey); }
                        if (hit == null && row.Leader != null && byMeter.ContainsKey(row.Leader.ItemMeterKey))
                        { hit = byMeter[row.Leader.ItemMeterKey]; shown.Add(row.Leader.ItemMeterKey); }
                        if (hit == null) continue;
                        MeterBillLine lead = row.Leader;
                        string item = lead.ACItemCode ?? "";
                        string baseText = ScpInvoiceBuilder.ComposeLineDescription(lead);
                        if (descFromItem && item.Length > 0)
                        {
                            string d;
                            if (!itemDesc.TryGetValue(item, out d))
                            {
                                object o = db.ExecuteScalar("SELECT ISNULL(Description,'') FROM dbo.Item WHERE ItemCode = ?", item);
                                d = o == null || o == DBNull.Value ? "" : Convert.ToString(o).Trim();
                                itemDesc[item] = d;
                            }
                            if (d.Length > 0) baseText = d;
                        }
                        string composed = ScpInvoiceBuilder.ComposeFoldedDescription(row, baseText) ?? "";
                        int br = composed.IndexOf("\r\n", StringComparison.Ordinal);
                        RenewalPreviewLine p = new RenewalPreviewLine();
                        p.ItemMeterKey = hit.ItemMeterKey;
                        p.ServiceItemNo = hit.ServiceItemNo;
                        p.Text = br >= 0 ? composed.Substring(0, br) : composed;
                        p.ItemCode = item;
                        p.TaxCode = tax.CodeFor(item);
                        p.Qty = row.PrintQty;
                        p.UnitPrice = row.PrintUnitPrice;
                        p.Amount = row.PrintTotal;
                        res.Add(p);
                        // each renewed machine on the line: does it bill the new price? (an agreed group price in the
                        // contract's Billing Setup, a free month or a strategy decides otherwise)
                        if (notes != null)
                            foreach (MeterBillLine m in row.Members)
                            {
                                RenewalLine mx;
                                if (!byMeter.TryGetValue(m.ItemMeterKey, out mx)) continue;
                                decimal expect = mx.NewPrice * Math.Max(1, m.RentalMonthsBilled);
                                if (Math.Abs(m.Charge - expect) < 0.005m) continue;
                                notes.Add(mx.ServiceItemNo + ": the " + MonthLabel(year * 100 + month) + " invoice bills its rent at " + Money(m.Charge) + ", not " + Money(expect) +
                                          (string.IsNullOrEmpty(m.StrategyNote) ? " -- an agreed price in the contract's Billing Setup decides it; check there."
                                                                                : " (" + m.StrategyNote + ")."));
                            }
                    }
                }
            }
            foreach (KeyValuePair<long, RenewalLine> kv in byMeter)
            {
                if (shown.Contains(kv.Key)) continue;
                RenewalPreviewLine p = new RenewalPreviewLine();
                p.ItemMeterKey = kv.Key;
                p.ServiceItemNo = kv.Value.ServiceItemNo;
                DataRow r;
                if (!rowOf.TryGetValue(kv.Key, out r))
                    p.NotBilled = q.RentalBasis == 'P' ? "no rental month is due on it: before the new start, or the contract's last month" : "not due";
                else if (S(r["InvoicedDocNo"]).Trim().Length > 0) p.NotBilled = "this month is already invoiced: " + S(r["InvoicedDocNo"]).Trim();
                else p.NotBilled = "nothing to bill on it";
                res.Add(p);
            }
            // the known (n/N) issue: with the month's copies the counter follows the day the invoice is made
            if (notes != null && q.RentalBasis != 'P' && Period(DateTime.Today) != year * 100 + month)
                foreach (KeyValuePair<long, RenewalLine> kv in byMeter)
                {
                    int k = ScpStrategy.RentalPeriodN(kv.Value.NewStart.Value, 'A', year, month);
                    notes.Add(kv.Value.ServiceItemNo + ": billed with the month's copies, the (n/N) above follows TODAY's month (known issue, not changed here); " +
                              "for " + MonthLabel(year * 100 + month) + " the term's own month is " + Math.Max(1, k) + "/" + kv.Value.NewMonths + ".");
                    break;
                }
            return res;
        }

        // ───────────────────────────── apply ─────────────────────────────

        /// <summary>
        /// Saves the renewal: checks it (errors stop it), then in ONE transaction re-reads the contract
        /// and the ticked meters and refuses if anything changed since they were loaded or a newer stamp
        /// now overlaps, updates the meters in place, the machines' own expiry / Ref No, the contract's
        /// expiry / Ref No (and re-activates it when the expiry auto-retire had set it inactive), and
        /// writes the zSCP2_ContractRenewal rows and the audit rows. <paramref name="user"/> is who did it
        /// (null = the logged-in AutoCount user).
        /// </summary>
        public static RenewalResult Apply(DBSetting db, RenewalRequest q, string user)
        {
            RenewalResult res = new RenewalResult();
            res.Check = Check(db, q, true);
            if (!res.Check.Ok) { res.Message = "Not renewed:\r\n" + string.Join("\r\n", res.Check.Errors.ToArray()); return res; }
            string by = string.IsNullOrEmpty(user) ? ScpContractAudit.CurrentUser() : user;
            if (by.Length > 60) by = by.Substring(0, 60);
            Guid id = Guid.NewGuid();
            string newRef = (q.NewRefNo ?? "").Trim();
            DateTime newExp = q.NewExpiry.Value.Date;

            using (SqlConnection cn = new SqlConnection(db.ConnectionString))
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction(IsolationLevel.ReadCommitted))
                {
                    try
                    {
                        // 1. the contract as loaded?
                        string cExp, cRef, cInactive, cReason;
                        using (SqlCommand c = new SqlCommand(
                            "SELECT ServiceExpiryDate, ISNULL(ReferenceNo,''), ISNULL(Inactive,'N'), ISNULL(InactiveReason,'') " +
                            "FROM dbo.zSCP2_Contract WITH (UPDLOCK, HOLDLOCK) WHERE ContractKey = @ck", cn, tx))
                        {
                            c.Parameters.AddWithValue("@ck", q.ContractKey);
                            using (SqlDataReader r = c.ExecuteReader())
                            {
                                if (!r.Read()) throw new RenewalConflict("The contract is not in the database any more.");
                                cExp = r.IsDBNull(0) ? "" : r.GetDateTime(0).ToString("yyyy-MM-dd");
                                cRef = r.GetString(1); cInactive = r.GetString(2); cReason = r.GetString(3);
                            }
                        }
                        string qExp = q.OldExpiry.HasValue ? q.OldExpiry.Value.ToString("yyyy-MM-dd") : "";
                        if (cExp != qExp || cRef != (q.OldRefNo ?? "") || (cInactive == "Y") != q.Inactive
                            || (q.Inactive && !string.Equals(cReason.Trim(), (q.InactiveReason ?? "").Trim(), StringComparison.Ordinal)))
                            throw new RenewalConflict("The contract was changed since this renewal was opened (expiry, Ref No or Inactive). Open it again.");

                        // 1b. the ticked machines as loaded (their own expiry and Ref No are rewritten below)
                        HashSet<long> seenItem = new HashSet<long>();
                        foreach (RenewalLine x in q.Lines)
                        {
                            if (!x.Tick || !seenItem.Add(x.ItemKey)) continue;
                            using (SqlCommand c = new SqlCommand(
                                "SELECT ServiceExpiryDate, ISNULL(ReferenceNo,''), ContractKey FROM dbo.zSCP2_Item WITH (UPDLOCK, HOLDLOCK) WHERE ItemKey = @ik", cn, tx))
                            {
                                c.Parameters.AddWithValue("@ik", x.ItemKey);
                                using (SqlDataReader r = c.ExecuteReader())
                                {
                                    if (!r.Read()) throw new RenewalConflict(x.ServiceItemNo + ": the machine is not there any more.");
                                    DateTime? ie = r.IsDBNull(0) ? (DateTime?)null : r.GetDateTime(0).Date;
                                    bool sameItem = ie == x.ItemExpiry && r.GetString(1) == (x.ItemRefNo ?? "")
                                                    && !r.IsDBNull(2) && r.GetInt64(2) == q.ContractKey;
                                    if (!sameItem) throw new RenewalConflict(x.ServiceItemNo + ": the machine was changed since this renewal was opened (expiry, Ref No or contract). Open it again.");
                                }
                            }
                        }

                        // 2. the meters as loaded, and no newer stamp inside the new term
                        foreach (RenewalLine x in q.Lines)
                        {
                            if (!x.Tick || !x.HasRental) continue;
                            using (SqlCommand c = new SqlCommand(
                                "SELECT m.ItemKey, m.MeterTypeCode, ISNULL(m.ChargesRate,0), ISNULL(m.MinimumCharges,0), ISNULL(m.RentalMonths,0), m.RentalStartDate, i.ContractKey " +
                                "FROM dbo.zSCP2_ItemMeter m WITH (UPDLOCK, HOLDLOCK) JOIN dbo.zSCP2_Item i ON i.ItemKey = m.ItemKey WHERE m.ItemMeterKey = @mk", cn, tx))
                            {
                                c.Parameters.AddWithValue("@mk", x.ItemMeterKey);
                                using (SqlDataReader r = c.ExecuteReader())
                                {
                                    if (!r.Read()) throw new RenewalConflict(x.ServiceItemNo + ": the rental meter is not there any more.");
                                    bool same = r.GetInt64(0) == x.ItemKey && r.GetString(1) == x.OldMeterType
                                        && r.GetDecimal(2) == x.OldRate && r.GetDecimal(3) == x.OldMinCharges
                                        && !r.IsDBNull(6) && r.GetInt64(6) == q.ContractKey;
                                    // what the row itself holds (the loaded OldMonths / OldStart may be the invoice's fallbacks)
                                    if (r.GetInt32(4) != x.StoredMonths) same = false;
                                    if (r.IsDBNull(5) ? x.StoredStart.HasValue : (!x.StoredStart.HasValue || r.GetDateTime(5).Date != x.StoredStart.Value)) same = false;
                                    if (!same) throw new RenewalConflict(x.ServiceItemNo + " " + x.OldMeterType + ": the meter was changed since this renewal was opened. Open it again.");
                                }
                            }
                            using (SqlCommand c = new SqlCommand(
                                "SELECT ISNULL(MAX(PeriodYear * 100 + PeriodMonth), 0) FROM dbo.zSCP2_MeterEntry WITH (UPDLOCK, HOLDLOCK) " +
                                "WHERE ItemMeterKey = @mk AND (InvoicedDocKey IS NOT NULL OR ISNULL(InvoicedDocNo,'') <> '')", cn, tx))
                            {
                                c.Parameters.AddWithValue("@mk", x.ItemMeterKey);
                                int p = Convert.ToInt32(c.ExecuteScalar());
                                int paid = p > 0 ? (q.RentalBasis == 'P' ? PeriodAdd(p, 1) : p) : 0;
                                if (p != x.LastBilledPeriod || (paid > 0 && Period(x.NewStart.Value) <= paid))
                                    throw new RenewalConflict(x.ServiceItemNo + " " + x.OldMeterType + ": it was invoiced again since this renewal was opened (up to " +
                                                              MonthLabel(p) + "). Open it again.");
                            }
                        }

                        // 3. the meters, in place
                        foreach (RenewalLine x in q.Lines)
                        {
                            if (!x.Tick || !x.HasRental) continue;
                            TypeInfo ti = ReadType(db, x.NewMeterType);
                            bool typeChanged = !ti.Code.Equals(x.OldMeterType, StringComparison.OrdinalIgnoreCase);
                            // the per-meter description defaults from the type; a new type brings its own
                            string newDesc = typeChanged ? ti.Description : x.OldDescription;
                            using (SqlCommand c = new SqlCommand(
                                "UPDATE dbo.zSCP2_ItemMeter SET MeterTypeCode = @t, Description = @d, ChargesRate = @p, MinimumCharges = 0, " +
                                "RentalMonths = @n, RentalStartDate = @s, LastModified = GETDATE() WHERE ItemMeterKey = @mk", cn, tx))
                            {
                                c.Parameters.AddWithValue("@t", ti.Code);
                                c.Parameters.AddWithValue("@d", newDesc ?? "");
                                c.Parameters.AddWithValue("@p", x.NewPrice);
                                c.Parameters.AddWithValue("@n", x.NewMonths);
                                c.Parameters.AddWithValue("@s", x.NewStart.Value.Date);
                                c.Parameters.AddWithValue("@mk", x.ItemMeterKey);
                                if (c.ExecuteNonQuery() != 1) throw new RenewalConflict(x.ServiceItemNo + ": the meter could not be updated.");
                            }
                            res.MetersRenewed++;
                            string cno = q.ContractNo;
                            if (typeChanged) Audit(cn, tx, by, q, x, id, "MeterTypeCode", x.OldMeterType, ti.Code);
                            if (typeChanged && (x.OldDescription ?? "") != (newDesc ?? "")) Audit(cn, tx, by, q, x, id, "MeterDescription", x.OldDescription, newDesc);
                            if (x.OldRate != x.NewPrice) Audit(cn, tx, by, q, x, id, "ChargesRate", ScpContractAudit.Normalise(x.OldRate), ScpContractAudit.Normalise(x.NewPrice));
                            if (x.OldMinCharges != 0m) Audit(cn, tx, by, q, x, id, "MinimumCharges", ScpContractAudit.Normalise(x.OldMinCharges), "0");
                            if (x.StoredMonths != x.NewMonths) Audit(cn, tx, by, q, x, id, "RentalMonths", x.StoredMonths.ToString(CultureInfo.InvariantCulture), x.NewMonths.ToString(CultureInfo.InvariantCulture));
                            if (!x.StoredStart.HasValue || x.StoredStart.Value != x.NewStart.Value.Date)
                                Audit(cn, tx, by, q, x, id, "RentalStartDate", ScpContractAudit.Normalise(x.StoredStart.HasValue ? (object)x.StoredStart.Value : null),
                                      ScpContractAudit.Normalise(x.NewStart.Value.Date));
                        }

                        // 4. the ticked machines: their own expiry (where they have one) and Ref No (where it followed the contract)
                        HashSet<long> doneItem = new HashSet<long>();
                        Dictionary<long, DateTime?> newItemExp = new Dictionary<long, DateTime?>();
                        foreach (RenewalLine x in q.Lines)
                        {
                            if (!x.Tick || !doneItem.Add(x.ItemKey)) continue;
                            DateTime? ne = x.ItemExpiry.HasValue ? (DateTime?)newExp : null;
                            newItemExp[x.ItemKey] = ne;
                            bool refFollows = newRef.Length > 0 && newRef != (x.ItemRefNo ?? "")
                                              && ((x.ItemRefNo ?? "").Trim().Length == 0 || x.ItemRefNo == q.OldRefNo);
                            bool expChanges = x.ItemExpiry.HasValue && x.ItemExpiry.Value != newExp;
                            if (!refFollows && !expChanges) continue;
                            using (SqlCommand c = new SqlCommand(
                                "UPDATE dbo.zSCP2_Item SET ServiceExpiryDate = CASE WHEN @e = 1 THEN @exp ELSE ServiceExpiryDate END, " +
                                "ReferenceNo = CASE WHEN @rf = 1 THEN @ref ELSE ReferenceNo END, LastModified = GETDATE() WHERE ItemKey = @ik", cn, tx))
                            {
                                c.Parameters.AddWithValue("@e", expChanges ? 1 : 0);
                                c.Parameters.AddWithValue("@exp", newExp);
                                c.Parameters.AddWithValue("@rf", refFollows ? 1 : 0);
                                c.Parameters.AddWithValue("@ref", newRef);
                                c.Parameters.AddWithValue("@ik", x.ItemKey);
                                c.ExecuteNonQuery();
                            }
                            if (expChanges) { Audit(cn, tx, by, q, x, id, "ItemServiceExpiryDate", ScpContractAudit.Normalise(x.ItemExpiry.Value), ScpContractAudit.Normalise(newExp), true); res.MachinesExtended++; }
                            if (refFollows) Audit(cn, tx, by, q, x, id, "ItemReferenceNo", x.ItemRefNo, newRef, true);
                        }

                        // 5. the contract
                        bool reactivate = q.AutoRetired;
                        using (SqlCommand c = new SqlCommand(
                            "UPDATE dbo.zSCP2_Contract SET ServiceExpiryDate = @exp, " +
                            "ReferenceNo = CASE WHEN @ref <> N'' THEN @ref ELSE ReferenceNo END, " +
                            "Inactive = CASE WHEN @re = 1 THEN 'N' ELSE Inactive END, " +
                            "InactiveDate = CASE WHEN @re = 1 THEN NULL ELSE InactiveDate END, " +
                            "InactiveReason = CASE WHEN @re = 1 THEN NULL ELSE InactiveReason END, " +
                            "Modified = GETDATE(), ModifiedBy = @by, LastModified = GETDATE() WHERE ContractKey = @ck", cn, tx))
                        {
                            c.Parameters.AddWithValue("@exp", newExp);
                            c.Parameters.AddWithValue("@ref", newRef);
                            c.Parameters.AddWithValue("@re", reactivate ? 1 : 0);
                            c.Parameters.AddWithValue("@by", by.Length > 20 ? by.Substring(0, 20) : by);
                            c.Parameters.AddWithValue("@ck", q.ContractKey);
                            if (c.ExecuteNonQuery() != 1) throw new RenewalConflict("The contract could not be updated.");
                        }
                        res.Reactivated = reactivate;
                        if (!q.OldExpiry.HasValue || q.OldExpiry.Value != newExp)
                            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, null, null, id, ScpContractAudit.SOURCE_RENEWAL,
                                "ServiceExpiryDate", ScpContractAudit.Normalise(q.OldExpiry.HasValue ? (object)q.OldExpiry.Value : null), ScpContractAudit.Normalise(newExp), by);
                        if (newRef.Length > 0 && newRef != (q.OldRefNo ?? ""))
                            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, null, null, id, ScpContractAudit.SOURCE_RENEWAL, "ReferenceNo", q.OldRefNo, newRef, by);
                        if (reactivate)
                        {
                            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, null, null, id, ScpContractAudit.SOURCE_RENEWAL, "Inactive", "Y", "N", by);
                            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, null, null, id, ScpContractAudit.SOURCE_RENEWAL, "InactiveReason", q.InactiveReason, "", by);
                        }

                        // 6. the record: one row per renewed meter (or machine without one whose own expiry moved);
                        // when none of those is written, one contract-level row (ItemKey NULL), so the history shows it
                        List<RenewalLine> recLines = new List<RenewalLine>();
                        foreach (RenewalLine x in q.Lines)
                            if (x.Tick && (x.HasRental || (newItemExp.ContainsKey(x.ItemKey) && newItemExp[x.ItemKey].HasValue))) recLines.Add(x);
                        if (recLines.Count == 0) recLines.Add(null);
                        foreach (RenewalLine x0 in recLines)
                        {
                            RenewalLine x = x0 ?? new RenewalLine();
                            using (SqlCommand c = new SqlCommand(
                                "INSERT INTO dbo." + TABLE + " (RenewalId, ContractKey, ContractNo, ItemKey, ServiceItemNo, ItemMeterKey, " +
                                "OldMeterTypeCode, NewMeterTypeCode, OldChargesRate, OldMinimumCharges, NewChargesRate, OldRentalMonths, NewRentalMonths, " +
                                "OldRentalStart, NewRentalStart, RentalBasis, OldItemExpiry, NewItemExpiry, OldContractExpiry, NewContractExpiry, " +
                                "OldRefNo, NewRefNo, LastBilledPeriod, PaidUpTo, Reactivated, Remark, RenewedBy) VALUES " +
                                "(@id, @ck, @no, @ik, @ino, @mk, @ot, @nt, @or, @om, @nr, @on, @nn, @os, @ns, @b, @oie, @nie, @oce, @nce, @oref, @nref, @lb, @pu, @re, @rm, @by)", cn, tx))
                            {
                                c.Parameters.AddWithValue("@id", id);
                                c.Parameters.AddWithValue("@ck", q.ContractKey);
                                c.Parameters.AddWithValue("@no", Cut(q.ContractNo, 50));
                                c.Parameters.AddWithValue("@ik", x0 == null ? DBNull.Value : (object)x.ItemKey);
                                c.Parameters.AddWithValue("@ino", Cut(x.ServiceItemNo, 50));
                                c.Parameters.AddWithValue("@mk", x.HasRental ? (object)x.ItemMeterKey : DBNull.Value);
                                c.Parameters.AddWithValue("@ot", x.HasRental ? (object)x.OldMeterType : DBNull.Value);
                                c.Parameters.AddWithValue("@nt", x.HasRental ? (object)ReadType(db, x.NewMeterType).Code : DBNull.Value);
                                c.Parameters.AddWithValue("@or", x.HasRental ? (object)x.OldRate : DBNull.Value);
                                c.Parameters.AddWithValue("@om", x.HasRental ? (object)x.OldMinCharges : DBNull.Value);
                                c.Parameters.AddWithValue("@nr", x.HasRental ? (object)x.NewPrice : DBNull.Value);
                                c.Parameters.AddWithValue("@on", x.HasRental ? (object)x.StoredMonths : DBNull.Value);
                                c.Parameters.AddWithValue("@nn", x.HasRental ? (object)x.NewMonths : DBNull.Value);
                                c.Parameters.AddWithValue("@os", x.HasRental && x.StoredStart.HasValue ? (object)x.StoredStart.Value : DBNull.Value);
                                c.Parameters.AddWithValue("@ns", x.HasRental ? (object)x.NewStart.Value.Date : DBNull.Value);
                                c.Parameters.AddWithValue("@b", q.RentalBasis.ToString());
                                c.Parameters.AddWithValue("@oie", x.ItemExpiry.HasValue ? (object)x.ItemExpiry.Value : DBNull.Value);
                                DateTime? nie = x0 != null && newItemExp.ContainsKey(x.ItemKey) ? newItemExp[x.ItemKey] : x.ItemExpiry;
                                c.Parameters.AddWithValue("@nie", nie.HasValue ? (object)nie.Value : DBNull.Value);
                                c.Parameters.AddWithValue("@oce", q.OldExpiry.HasValue ? (object)q.OldExpiry.Value : DBNull.Value);
                                c.Parameters.AddWithValue("@nce", newExp);
                                c.Parameters.AddWithValue("@oref", Cut(q.OldRefNo, 80));
                                c.Parameters.AddWithValue("@nref", newRef.Length > 0 ? (object)Cut(newRef, 80) : DBNull.Value);
                                c.Parameters.AddWithValue("@lb", x.LastBilledPeriod);
                                c.Parameters.AddWithValue("@pu", x.PaidUpTo);
                                c.Parameters.AddWithValue("@re", reactivate ? "Y" : "N");
                                c.Parameters.AddWithValue("@rm", (q.Remark ?? "").Trim().Length > 0 ? (object)Cut(q.Remark.Trim(), MAX_REMARK) : DBNull.Value);
                                c.Parameters.AddWithValue("@by", by);
                                c.ExecuteNonQuery();
                            }
                        }
                        if ((q.Remark ?? "").Trim().Length > 0)
                            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, null, null, id, ScpContractAudit.SOURCE_RENEWAL, "RenewalRemark", null, Cut(q.Remark.Trim(), MAX_REMARK), by);
                        tx.Commit();
                    }
                    catch (RenewalConflict ex)
                    {
                        try { tx.Rollback(); } catch { }
                        res.Message = "Not renewed: " + ex.Message;
                        return res;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
            res.Done = true;
            res.RenewalId = id;
            res.Message = "Renewed " + q.ContractNo + ": " + res.MetersRenewed + " rental meter(s), expiry " + D(q.OldExpiry) + " -> " + D(newExp) +
                          (res.Reactivated ? ", active again" : "") + ".";
            return res;
        }

        private sealed class RenewalConflict : Exception
        {
            public RenewalConflict(string m) : base(m) { }
        }

        private static void Audit(SqlConnection cn, SqlTransaction tx, string by, RenewalRequest q, RenewalLine x, Guid id, string field, string ov, string nv)
        {
            Audit(cn, tx, by, q, x, id, field, ov, nv, false);
        }

        private static void Audit(SqlConnection cn, SqlTransaction tx, string by, RenewalRequest q, RenewalLine x, Guid id, string field, string ov, string nv, bool itemOnly)
        {
            ScpContractAudit.WriteRow(cn, tx, q.ContractKey, q.ContractNo, x.ItemKey, itemOnly || !x.HasRental ? (long?)null : x.ItemMeterKey,
                                      id, ScpContractAudit.SOURCE_RENEWAL, field, ov, nv, by);
        }

        private static string Cut(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) : s; }

        // ───────────────────────────── history ─────────────────────────────

        /// <summary>The contract's renewals, newest first, a row per meter: what the dialog's history
        /// list and the contract's "Renewal History" show.</summary>
        public static DataTable History(DBSetting db, long contractKey)
        {
            if (!TableExists(db)) return new DataTable();
            return db.GetDataTable(
                "SELECT RenewalKey, RenewalId, RenewedAt AS [Renewed At], RenewedBy AS [By], ServiceItemNo AS [Machine], " +
                "ISNULL(OldMeterTypeCode,'') + CASE WHEN ISNULL(NewMeterTypeCode,'') <> ISNULL(OldMeterTypeCode,'') THEN ' -> ' + ISNULL(NewMeterTypeCode,'') ELSE '' END AS [Meter], " +
                "OldChargesRate AS [Old Price], OldMinimumCharges AS [Old Min], NewChargesRate AS [New Price], " +
                "OldRentalMonths AS [Old N], NewRentalMonths AS [New N], OldRentalStart AS [Old Start], NewRentalStart AS [New Start], " +
                "CASE RentalBasis WHEN 'P' THEN 'In advance' WHEN 'A' THEN 'With copies' ELSE '' END AS [Basis], " +
                "OldContractExpiry AS [Old Expiry], NewContractExpiry AS [New Expiry], OldItemExpiry AS [Old Machine Expiry], NewItemExpiry AS [New Machine Expiry], " +
                "ISNULL(OldRefNo,'') AS [Old Ref], ISNULL(NewRefNo,'') AS [New Ref], " +
                "CASE WHEN LastBilledPeriod > 0 THEN LastBilledPeriod ELSE NULL END AS [Last Billed (yyyymm)], " +
                "CASE WHEN PaidUpTo > 0 THEN PaidUpTo ELSE NULL END AS [Paid Up To (yyyymm)], " +
                "Reactivated, ISNULL(Remark,'') AS [Remark], ItemMeterKey " +
                "FROM dbo." + TABLE + " WHERE ContractKey = " + contractKey + " ORDER BY RenewedAt DESC, RenewalKey", false);
        }

        /// <summary>A one-paragraph summary of the loaded contract, for the dialog's header.</summary>
        public static string Summary(RenewalRequest q)
        {
            if (q == null) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append(q.ContractNo).Append("  ").Append(q.DebtorCode).Append(" ").Append(q.DebtorName);
            sb.Append("\r\nStart ").Append(D(q.ContractStart)).Append(", expires ").Append(D(q.OldExpiry));
            sb.Append(", rental ").Append(q.RentalBasis == 'P' ? "billed in advance" : "billed with the month's copies");
            if (q.Inactive) sb.Append(", INACTIVE (").Append(q.InactiveReason).Append(")");
            if (q.LastHandledPeriod > 0) sb.Append(", last billed ").Append(MonthLabel(q.LastHandledPeriod));
            else sb.Append(", not billed by the plug-in yet");
            return sb.ToString();
        }
    }
}
