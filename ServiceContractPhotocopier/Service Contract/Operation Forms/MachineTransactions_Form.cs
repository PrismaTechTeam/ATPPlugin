using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// "Machine Transactions" (user 14/12/2026): opened from the Contract Card Inquiry for the selected
    /// machine. Three tabs: its invoices (number, date, created date-time, meter / rental / other amounts),
    /// its meter usage per invoice (previous and current reading with their date-time, usage, FOC, rebate,
    /// billed qty, rate, amount) and its rental lines (month n of N). Double-click any row (or Open Invoice)
    /// opens the invoice in AutoCount's own invoice screen, in view mode. Read-only: nothing here writes.
    ///
    /// Where a machine's invoices come from:
    ///  - Master Accounting's meter invoices (MRyymm.nnnn, synced into this book). Their header reads
    ///    "Billing- [CSSI n] ... S/N:serial". A machine's own CSSI = its Service Item No; a machine of a group
    ///    (Service Item No "CSSI n.01", ".02" ...) is billed on the group's combined bill "[CSSI n.C]" (meters),
    ///    "[CSSI n.R]" (rental) or "[CSSI n.M]"; and an invoice whose header names the machine's serial number is
    ///    the same machine under an earlier CSSI or customer. On AED_ATPNEW (14/12/2026) the CSSI rules find
    ///    invoices for 2,062 of the 2,178 machines; most of the rest are new machines not billed yet.
    ///  - This plug-in's own billing: zSCP2_MeterEntry.InvoicedDocKey, zSCP_MeterTrans.SalesInvoiceDocKey and
    ///    zSCP2_MeterReadingLog.DocNo of the machine's meters.
    /// Each meter line of a Master invoice keeps, in its further description, the 15 values Master printed:
    /// a header line "1. Mt Type; 2. Mt Name; ..." and then one value per line (checked on 4,000 lines of
    /// 2018-2026: always 15 values, dates as "28 Sep 2026 12:34:38 pm").
    /// </summary>
    public partial class MachineTransactions_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly long _itemKey;

        private const string LAYOUT_KEY = "SCP_MACHINE_TXN";   // dbo.Layout.FormName prefix, one per grid
        private const string METER_FD_HEADER = "1. Mt Type;";

        private static readonly System.Drawing.Color COLOR_CANCELLED_FORE = System.Drawing.Color.FromArgb(150, 150, 150);

        public MachineTransactions_Form()
        {
            InitializeComponent();
        }

        public MachineTransactions_Form(DBSetting db, long itemKey) : this()
        {
            _db = db;
            _itemKey = itemKey;
        }

        private void MachineTransactions_Form_Load(object sender, EventArgs e)
        {
            if (_db == null || _itemKey <= 0) return;
            Cursor old = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                LoadAll();
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Could not load this machine's transactions:\r\n" + ex.Message, "Machine Transactions",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor.Current = old;
            }
        }

        // ───────────────────── loading ─────────────────────

        private void LoadAll()
        {
            DataTable mt = _db.GetDataTable(
                "SELECT i.ItemKey, ISNULL(i.ServiceItemNo,'') AS ServiceItemNo, ISNULL(i.SerialNumber,'') AS SerialNo, " +
                "  ISNULL(i.ItemCode,'') AS MachineModel, ISNULL(it.Description,'') AS ModelDescription, ISNULL(i.Description,'') AS Location, " +
                "  c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, ISNULL(c.RentalBasis,'A') AS RentalBasis, " +
                "  ISNULL(i.ServiceExpiryDate, c.ServiceExpiryDate) AS ExpiryDate " +
                "FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode LEFT JOIN dbo.Item it ON it.ItemCode = i.ItemCode " +
                "WHERE i.ItemKey = " + _itemKey, false);
            if (mt.Rows.Count == 0)
            {
                LblMachine.Text = "This machine no longer exists.";
                return;
            }
            DataRow machine = mt.Rows[0];
            string serviceItemNo = Str(machine["ServiceItemNo"]).Trim();
            string serial = Str(machine["SerialNo"]).Trim();
            string groupNo = GroupOf(serviceItemNo);
            this.Text = "Machine Transactions - " + serviceItemNo + (serial.Length > 0 ? "  S/N " + serial : "");

            // 1. which invoices belong to this machine, and why
            Dictionary<long, string> foundBy = FindInvoices(serviceItemNo, groupNo, serial);
            LoadGroup(serviceItemNo, groupNo);
            string keyList = KeyList(foundBy.Keys);

            DataTable heads = keyList.Length == 0 ? null : _db.GetDataTable(
                "SELECT iv.DocKey, iv.DocNo, iv.DocDate, iv.CreatedTimeStamp, iv.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, " +
                "  ISNULL(iv.Description,'') AS Description, ISNULL(iv.NetTotal,0) AS NetTotal, ISNULL(iv.Tax,0) AS Tax, " +
                "  ISNULL(iv.FinalTotal,0) AS FinalTotal, ISNULL(iv.Cancelled,'F') AS Cancelled " +
                "FROM dbo.IV iv LEFT JOIN dbo.Debtor d ON d.AccNo = iv.DebtorCode WHERE iv.DocKey IN (" + keyList + ")", false);
            DataTable lines = keyList.Length == 0 ? null : _db.GetDataTable(
                "SELECT d.DocKey, d.Seq, ISNULL(d.ItemCode,'') AS ItemCode, ISNULL(d.Description,'') AS Description, " +
                "  ISNULL(d.Qty,0) AS Qty, ISNULL(d.UnitPrice,0) AS UnitPrice, ISNULL(d.SubTotal,0) AS SubTotal, " +
                "  CAST(d.FurtherDescription AS nvarchar(max)) AS FD " +
                "FROM dbo.IVDTL d WHERE d.ItemCode IS NOT NULL AND d.DocKey IN (" + keyList + ") ORDER BY d.DocKey, d.Seq", false);

            // the plug-in's own meter item codes (its meter lines carry no Master further description)
            HashSet<string> meterItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow r in _db.GetDataTable(
                "SELECT DISTINCT ACItemCode FROM dbo.zSCP_MeterType WHERE ISNULL(ACItemCode,'') <> ''", false).Rows)
                meterItems.Add(Str(r["ACItemCode"]).Trim());

            // the plug-in's reading log (its billed readings), keyed so Master lines of the same invoice are not shown twice
            DataTable log = _db.GetDataTable(
                "SELECT l.LogKey, ISNULL(l.DocNo,'') AS DocNo, iv.DocKey, iv.DocDate, ISNULL(iv.Cancelled,'F') AS Cancelled, " +
                "  im.MeterTypeCode, ISNULL(im.Description,'') AS MeterName, l.ReadingDate, l.LastReading, l.Reading, l.[Usage], " +
                "  l.FOCQty, l.RebatePct, l.BilledQty, l.UnitPrice, l.MinCharges, l.Charge, ISNULL(l.Source,'') AS Source, " +
                "  ISNULL(l.WaiveQty,0) AS WaiveQty, ISNULL(l.WaiveReason,'') AS WaiveReason " +
                "FROM dbo.zSCP2_MeterReadingLog l JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = l.ItemMeterKey " +
                "LEFT JOIN dbo.IV iv ON iv.DocNo = l.DocNo " +
                "WHERE im.ItemKey = " + _itemKey, false);
            DataTable unbilled = _db.GetDataTable(
                "SELECT t.MeterTypeCode, t.MeterTransDate, t.MeterTransReading, ISNULL(t.Remark,'') AS Remark " +
                "FROM dbo.zSCP_MeterTrans t WHERE t.ServiceItemKey = " + _itemKey + " AND t.SalesInvoiceDocKey IS NULL", false);

            DataTable invoices = NewInvoiceTable();
            DataTable usage = NewUsageTable();
            DataTable rental = NewRentalTable();

            Dictionary<long, DataRow> headByKey = new Dictionary<long, DataRow>();
            if (heads != null)
                foreach (DataRow h in heads.Rows) headByKey[Convert.ToInt64(h["DocKey"])] = h;

            HashSet<long> loggedDocs = new HashSet<long>();
            foreach (DataRow l in log.Rows)
                if (l["DocKey"] != DBNull.Value) loggedDocs.Add(Convert.ToInt64(l["DocKey"]));

            // amounts per invoice by kind, and this machine's own share of a group bill
            Dictionary<long, decimal[]> amounts = new Dictionary<long, decimal[]>();   // [meter, rental, other, this machine, this-machine lines]
            if (lines != null)
            {
                foreach (DataRow d in lines.Rows)
                {
                    long docKey = Convert.ToInt64(d["DocKey"]);
                    DataRow h;
                    if (!headByKey.TryGetValue(docKey, out h)) continue;
                    string itemCode = Str(d["ItemCode"]).Trim();
                    string descr = Str(d["Description"]).Trim();
                    string fd = Str(d["FD"]);
                    decimal subTotal = Dec(d["SubTotal"]);
                    int kind = KindOf(itemCode, descr, fd, meterItems);
                    string lineFor = LineFor(descr, foundBy[docKey] == "Combined bill");
                    decimal[] a;
                    if (!amounts.TryGetValue(docKey, out a)) { a = new decimal[5]; amounts[docKey] = a; }
                    a[kind] += subTotal;
                    if (lineFor == LINE_THIS) { a[3] += subTotal; a[4] += 1; }

                    if (kind == 0 && !loggedDocs.Contains(docKey) && fd.StartsWith(METER_FD_HEADER, StringComparison.Ordinal))
                        AddMasterUsage(usage, h, d, fd, lineFor);
                    else if (kind == 1)
                        AddRental(rental, h, d, lineFor);
                }
            }

            foreach (KeyValuePair<long, string> f in foundBy)
            {
                DataRow h;
                if (!headByKey.TryGetValue(f.Key, out h)) continue;
                decimal[] a;
                if (!amounts.TryGetValue(f.Key, out a)) a = new decimal[5];
                DataRow r = invoices.NewRow();
                r["DocKey"] = f.Key;
                r["Invoice No"] = Str(h["DocNo"]);
                r["Invoice Date"] = h["DocDate"];
                r["Created At"] = h["CreatedTimeStamp"];
                r["Billed To"] = Str(h["DebtorCode"]);
                r["Debtor Name"] = Str(h["DebtorName"]);
                r["Bill Ref"] = BillRef(Str(h["Description"]));
                r["Description"] = Str(h["Description"]);
                r["Meter"] = a[0];
                r["Rental"] = a[1];
                r["Other"] = a[2];
                // a group bill: only the lines that name this machine; nothing when none does (e.g. the combined meter)
                if (f.Value != "Combined bill") r["This Machine"] = a[0] + a[1] + a[2];
                else if (a[4] > 0) r["This Machine"] = a[3];
                r["Net Total"] = Dec(h["NetTotal"]);
                r["Tax"] = Dec(h["Tax"]);
                r["Total"] = Dec(h["FinalTotal"]);
                r["Cancelled"] = Cancelled(h["Cancelled"]);
                r["Found By"] = f.Value;
                invoices.Rows.Add(r);
            }

            foreach (DataRow l in log.Rows) AddPluginUsage(usage, l);
            foreach (DataRow t in unbilled.Rows) AddUnbilledReading(usage, t);

            invoices = Sorted(invoices, "[Invoice Date] DESC, [Invoice No] DESC");
            usage = Sorted(usage, "[Current Reading Date] DESC, [Invoice No] DESC, [Meter]");
            rental = Sorted(rental, "[Invoice Date] DESC, [Invoice No] DESC");

            string hide = ChkHideOther.Checked ? HIDE_OTHER_FILTER : "";
            _usageView = new DataView(usage, hide, "", DataViewRowState.CurrentRows);
            _rentalView = new DataView(rental, hide, "", DataViewRowState.CurrentRows);
            Bind(GridInvoices, GridViewInvoices, "Invoices", invoices, invoices, "Invoice No");
            Bind(GridUsage, GridViewUsage, "Usage", usage, _usageView, "Invoice No");
            Bind(GridRental, GridViewRental, "Rental", rental, _rentalView, "Invoice No");

            TabInvoices.Text = "1. Invoices (" + invoices.Rows.Count + ")";
            UpdateTabTitles();

            LblMachine.Text = MachineSummary(machine, foundBy);
            LblRental.Text = RentalSchedule(Str(machine["RentalBasis"]));
        }

        /// <summary>DocKey → how it was found. Plug-in links and the machine's own CSSI win over a group bill, which wins over the serial number.</summary>
        private Dictionary<long, string> FindInvoices(string serviceItemNo, string groupNo, string serial)
        {
            Dictionary<long, string> found = new Dictionary<long, string>();
            Dictionary<long, int> rank = new Dictionary<long, int>();
            StringBuilder sql = new StringBuilder();
            sql.Append("SELECT me.InvoicedDocKey AS DocKey, 0 AS Rnk, N'Plug-in billing' AS FoundBy, N'' AS Description " +
                       "FROM dbo.zSCP2_MeterEntry me JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = me.ItemMeterKey " +
                       "WHERE im.ItemKey = " + _itemKey + " AND me.InvoicedDocKey IS NOT NULL ");
            sql.Append("UNION ALL SELECT t.SalesInvoiceDocKey, 0, N'Plug-in billing', N'' FROM dbo.zSCP_MeterTrans t " +
                       "WHERE t.ServiceItemKey = " + _itemKey + " AND t.SalesInvoiceDocKey IS NOT NULL ");
            sql.Append("UNION ALL SELECT iv.DocKey, 0, N'Plug-in billing', N'' FROM dbo.zSCP2_MeterReadingLog l " +
                       "JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = l.ItemMeterKey JOIN dbo.IV iv ON iv.DocNo = l.DocNo " +
                       "WHERE im.ItemKey = " + _itemKey + " ");
            if (serviceItemNo.Length > 0)
            {
                sql.Append("UNION ALL SELECT iv.DocKey, 1, N'Service item', N'' FROM dbo.IV iv " +
                           "WHERE iv.Description LIKE N'%[[]" + Like(serviceItemNo) + "]%' ");
                // the group's combined bills: [CSSI n.C] (meters), [CSSI n.R] (rental), [CSSI n.M] ...;
                // for a machine numbered CSSI n.01 also the group's own [CSSI n]
                sql.Append("UNION ALL SELECT iv.DocKey, 2, N'Combined bill', N'' FROM dbo.IV iv " +
                           "WHERE iv.Description LIKE N'%[[]" + Like(groupNo) + ".[A-Z]]%' ");
                if (!string.Equals(groupNo, serviceItemNo, StringComparison.OrdinalIgnoreCase))
                    sql.Append("UNION ALL SELECT iv.DocKey, 2, N'Combined bill', N'' FROM dbo.IV iv " +
                               "WHERE iv.Description LIKE N'%[[]" + Like(groupNo) + "]%' ");
            }
            if (serial.Length >= 5)
                sql.Append("UNION ALL SELECT iv.DocKey, 3, N'Serial no.', ISNULL(iv.Description,'') FROM dbo.IV iv " +
                           "WHERE iv.Description LIKE N'%S%N%" + Like(serial) + "%' ");

            // "S/N:XZL00933", "S/N: XZL00933" - and not a longer serial that starts the same
            Regex serialRx = serial.Length >= 5
                ? new Regex(@"S\s*/\s*N\s*[:.]?\s*" + Regex.Escape(serial) + @"(?![A-Za-z0-9])", RegexOptions.IgnoreCase)
                : null;

            foreach (DataRow r in _db.GetDataTable(sql.ToString(), false).Rows)
            {
                if (r["DocKey"] == DBNull.Value) continue;
                long k = Convert.ToInt64(r["DocKey"]);
                int rk = Convert.ToInt32(r["Rnk"]);
                if (rk == 3 && (serialRx == null || !serialRx.IsMatch(Str(r["Description"])))) continue;
                int old;
                if (rank.TryGetValue(k, out old) && old <= rk) continue;
                rank[k] = rk;
                found[k] = Str(r["FoundBy"]);
            }
            return found;
        }

        /// <summary>0 = meter, 1 = rental, 2 = other (minimum charge, committed print, rebate ...).
        /// A group bill numbers its lines' items "01.RA-HSA 1UNIT_EB2B", "02.RA-..." - the number is dropped first.</summary>
        private static int KindOf(string itemCode, string descr, string fd, HashSet<string> meterItems)
        {
            bool masterMeter = fd.StartsWith(METER_FD_HEADER, StringComparison.Ordinal);
            string code = LINE_NO_RX.Replace(itemCode, "");
            if (code.StartsWith("RA", StringComparison.OrdinalIgnoreCase)) return 1;
            if (!masterMeter && descr.IndexOf("RENTAL", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            if (descr.StartsWith("MINIMUM", StringComparison.OrdinalIgnoreCase)) return 2;
            if (masterMeter || meterItems.Contains(itemCode)) return 0;
            return 2;
        }

        private static readonly Regex LINE_NO_RX = new Regex(@"^\d+\.");

        // ───────────────────── which machine a line of a group bill is for ─────────────────────
        // A group's combined bill has one line per machine (rental: "MONTHLY RENTAL (15/36) - PPD ALOR GAJAH BPK",
        // the machine's location), per model ("HSA 8UNIT IR-ADV DX 4935I - MONTHLY RENTAL", shared by the machines
        // of that model) or for the whole group (the combined meter "BK COPY + PRINT A4&A3", one summed reading).
        // The line goes to the group machine whose serial no. / location / model its text names - the longest
        // match, serial before location before model.

        private const string LINE_THIS = "This machine";
        private const string LINE_SHARED = "This machine + others (same model)";
        private const string LINE_GROUP = "Whole group";
        private const string LINE_OTHER = "Other machine";

        private sealed class GroupMachine
        {
            public long ItemKey;
            public string Serial;
            public string Location;
            public string Model;
            public HashSet<string> LocationWords;
        }

        // Master's line texts shorten the school names the machine locations spell out
        // ("SK PULAU SEBANG" = "SEKOLAH KEBANGSAAN PULAU SEBANG", "SJK(T) ..." = "SEKOLAH JENIS KEBANGSAAN (T) ...").
        private static readonly string[][] ABBREVIATIONS =
        {
            new string[] { "SEKOLAH JENIS KEBANGSAAN", "SJK" },
            new string[] { "SEKOLAH MENENGAH KEBANGSAAN", "SMK" },
            new string[] { "SEKOLAH KEBANGSAAN", "SK" },
            new string[] { "SEKOLAH MENENGAH", "SM" },
        };

        private static string Shorten(string s)
        {
            string u = Regex.Replace(s.ToUpperInvariant(), @"\s+", " ");
            foreach (string[] a in ABBREVIATIONS) u = u.Replace(a[0], a[1]);
            return u;
        }

        private static HashSet<string> Words(string s)
        {
            HashSet<string> w = new HashSet<string>();
            foreach (string p in Regex.Split(Shorten(s), @"[^A-Z0-9]+")) if (p.Length > 0) w.Add(p);
            return w;
        }

        private List<GroupMachine> _group = new List<GroupMachine>();

        private void LoadGroup(string serviceItemNo, string groupNo)
        {
            _group.Clear();
            DataTable t = _db.GetDataTable(
                "SELECT ItemKey, ISNULL(SerialNumber,'') AS SerialNo, ISNULL(Description,'') AS Location, ISNULL(ItemCode,'') AS Model " +
                "FROM dbo.zSCP2_Item WHERE ItemKey = " + _itemKey +
                " OR ServiceItemNo = N'" + groupNo.Replace("'", "''") + "' OR ServiceItemNo LIKE N'" + Like(groupNo) + ".[0-9]%'", false);
            foreach (DataRow r in t.Rows)
            {
                GroupMachine g = new GroupMachine();
                g.ItemKey = Convert.ToInt64(r["ItemKey"]);
                g.Serial = Norm(Str(r["SerialNo"]));
                g.Location = Norm(Shorten(Str(r["Location"])));
                g.Model = Norm(Str(r["Model"]));
                g.LocationWords = Words(Str(r["Location"]));
                _group.Add(g);
            }
        }

        private string LineFor(string lineText, bool combined)
        {
            if (!combined) return LINE_THIS;
            string text = Norm(Shorten(lineText));
            int best = 0;
            List<long> winners = new List<long>();
            foreach (GroupMachine g in _group)
            {
                int score = 0;
                if (g.Serial.Length >= 5 && text.Contains(g.Serial)) score = 3000 + g.Serial.Length;
                else if (g.Location.Length >= 6 && text.Contains(g.Location)) score = 2000 + g.Location.Length;
                else if (g.Model.Length >= 5 && text.Contains(g.Model)) score = 1000 + g.Model.Length;
                if (score == 0 || score < best) continue;
                if (score > best) { best = score; winners.Clear(); }
                winners.Add(g.ItemKey);
            }
            if (best == 0)
            {
                // a typo ("SK DEMANF TAHA" for "SK DEMANG TAHA"): the words after the last " - " against each
                // location's words; one clear best with at least 60% of the words the same
                int dash = lineText.LastIndexOf(" - ", StringComparison.Ordinal);
                HashSet<string> lw = Words(dash >= 0 ? lineText.Substring(dash + 3) : lineText);
                double top = 0, second = 0;
                long topKey = 0;
                foreach (GroupMachine g in _group)
                {
                    if (lw.Count == 0 || g.LocationWords.Count == 0) continue;
                    int same = 0;
                    foreach (string w in lw) if (g.LocationWords.Contains(w)) same++;
                    double ratio = (double)same / Math.Max(lw.Count, g.LocationWords.Count);
                    if (ratio > top) { second = top; top = ratio; topKey = g.ItemKey; }
                    else if (ratio > second) second = ratio;
                }
                if (top >= 0.6 && top > second) return topKey == _itemKey ? LINE_THIS : LINE_OTHER;
                return LINE_GROUP;
            }
            if (!winners.Contains(_itemKey)) return LINE_OTHER;
            return winners.Count == 1 ? LINE_THIS : LINE_SHARED;
        }

        /// <summary>Upper-case letters and digits only: "PPD ALOR GAJAH - BPK" → "PPDALORGAJAHBPK".</summary>
        private static string Norm(string s)
        {
            StringBuilder b = new StringBuilder(s.Length);
            foreach (char ch in s.ToUpperInvariant()) if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) b.Append(ch);
            return b.ToString();
        }

        // "Hide the other machines' lines of a group bill": the usage and rental grids show a DataView whose
        // RowFilter drops them (the grid's own filters stay the user's).
        private const string HIDE_OTHER_FILTER = "[Line For] <> '" + LINE_OTHER + "'";
        private DataView _usageView;
        private DataView _rentalView;

        private void ChkHideOther_CheckedChanged(object sender, EventArgs e)
        {
            string f = ChkHideOther.Checked ? HIDE_OTHER_FILTER : "";
            if (_usageView != null) _usageView.RowFilter = f;
            if (_rentalView != null) _rentalView.RowFilter = f;
            UpdateTabTitles();
        }

        private void UpdateTabTitles()
        {
            if (_usageView != null) TabUsage.Text = "2. Meter Usage (" + _usageView.Count + ")";
            if (_rentalView != null) TabRental.Text = "3. Rental (" + _rentalView.Count + ")";
        }

        // ───────────────────── rows ─────────────────────

        private static DataTable NewInvoiceTable()
        {
            DataTable t = new DataTable("Invoices");
            t.Columns.Add("DocKey", typeof(long));
            t.Columns.Add("Invoice No", typeof(string));
            t.Columns.Add("Invoice Date", typeof(DateTime));
            t.Columns.Add("Created At", typeof(DateTime));
            t.Columns.Add("Billed To", typeof(string));
            t.Columns.Add("Debtor Name", typeof(string));
            t.Columns.Add("Bill Ref", typeof(string));
            t.Columns.Add("Description", typeof(string));
            t.Columns.Add("Meter", typeof(decimal));
            t.Columns.Add("Rental", typeof(decimal));
            t.Columns.Add("Other", typeof(decimal));
            t.Columns.Add("This Machine", typeof(decimal));
            t.Columns.Add("Net Total", typeof(decimal));
            t.Columns.Add("Tax", typeof(decimal));
            t.Columns.Add("Total", typeof(decimal));
            t.Columns.Add("Cancelled", typeof(string));
            t.Columns.Add("Found By", typeof(string));
            return t;
        }

        private static DataTable NewUsageTable()
        {
            DataTable t = new DataTable("Usage");
            t.Columns.Add("DocKey", typeof(long));
            t.Columns.Add("Invoice No", typeof(string));
            t.Columns.Add("Invoice Date", typeof(DateTime));
            t.Columns.Add("Meter", typeof(string));
            t.Columns.Add("Item Code", typeof(string));
            t.Columns.Add("Previous Reading Date", typeof(DateTime));
            t.Columns.Add("Previous Reading", typeof(decimal));
            t.Columns.Add("Current Reading Date", typeof(DateTime));
            t.Columns.Add("Current Reading", typeof(decimal));
            t.Columns.Add("Usage", typeof(decimal));
            t.Columns.Add("FOC", typeof(decimal));
            t.Columns.Add("Rebate %", typeof(decimal));
            t.Columns.Add("Rebate Qty", typeof(decimal));
            t.Columns.Add("Billed Qty", typeof(decimal));
            t.Columns.Add("Rate", typeof(decimal));
            t.Columns.Add("Min Charge", typeof(decimal));
            t.Columns.Add("Amount", typeof(decimal));
            t.Columns.Add("Bill Ref", typeof(string));
            t.Columns.Add("Line For", typeof(string));
            t.Columns.Add("Source", typeof(string));
            t.Columns.Add("Remark", typeof(string));
            t.Columns.Add("Cancelled", typeof(string));
            return t;
        }

        private static DataTable NewRentalTable()
        {
            DataTable t = new DataTable("Rental");
            t.Columns.Add("DocKey", typeof(long));
            t.Columns.Add("Invoice No", typeof(string));
            t.Columns.Add("Invoice Date", typeof(DateTime));
            t.Columns.Add("Created At", typeof(DateTime));
            t.Columns.Add("Rental Item", typeof(string));
            t.Columns.Add("Description", typeof(string));
            t.Columns.Add("Month", typeof(int));
            t.Columns.Add("Of Months", typeof(int));
            t.Columns.Add("Qty", typeof(decimal));
            t.Columns.Add("Unit Price", typeof(decimal));
            t.Columns.Add("Amount", typeof(decimal));
            t.Columns.Add("Billed To", typeof(string));
            t.Columns.Add("Bill Ref", typeof(string));
            t.Columns.Add("Line For", typeof(string));
            t.Columns.Add("Cancelled", typeof(string));
            return t;
        }

        /// <summary>One meter line of a Master Accounting invoice: the 15 values after the header line.</summary>
        private static void AddMasterUsage(DataTable usage, DataRow head, DataRow line, string fd, string lineFor)
        {
            string[] all = fd.Replace("\r", "").Split('\n');
            string[] v = new string[15];
            for (int i = 0; i < 15; i++) v[i] = i + 1 < all.Length ? all[i + 1].Trim() : "";

            DataRow r = usage.NewRow();
            r["DocKey"] = Convert.ToInt64(head["DocKey"]);
            r["Invoice No"] = Str(head["DocNo"]);
            r["Invoice Date"] = head["DocDate"];
            r["Meter"] = Str(line["Description"]).Trim();
            r["Item Code"] = Str(line["ItemCode"]).Trim();
            object prevDate = MasterDate(v[6], v[13]);
            object curDate = MasterDate(v[12], v[14]);
            r["Previous Reading Date"] = prevDate;
            r["Current Reading Date"] = curDate;
            decimal last, use;
            bool hasLast = TryDec(v[7], out last);
            bool hasUse = TryDec(v[8], out use);
            if (hasLast) r["Previous Reading"] = last;
            if (hasUse) r["Usage"] = use;
            if (hasLast && hasUse) r["Current Reading"] = last + use;
            SetDec(r, "FOC", v[4]);
            SetDec(r, "Rebate %", v[5]);
            SetDec(r, "Rebate Qty", v[11]);
            SetDec(r, "Min Charge", v[2]);
            r["Billed Qty"] = Dec(line["Qty"]);
            r["Rate"] = Dec(line["UnitPrice"]);
            r["Amount"] = Dec(line["SubTotal"]);
            r["Bill Ref"] = BillRef(Str(head["Description"]));
            r["Line For"] = lineFor;
            r["Source"] = "Master invoice";
            r["Remark"] = "";
            r["Cancelled"] = Cancelled(head["Cancelled"]);
            usage.Rows.Add(r);
        }

        /// <summary>A reading this plug-in billed (zSCP2_MeterReadingLog).</summary>
        private static void AddPluginUsage(DataTable usage, DataRow l)
        {
            DataRow r = usage.NewRow();
            if (l["DocKey"] != DBNull.Value) r["DocKey"] = Convert.ToInt64(l["DocKey"]);
            r["Invoice No"] = Str(l["DocNo"]);
            r["Invoice Date"] = l["DocDate"];
            r["Meter"] = Str(l["MeterName"]).Trim().Length > 0 ? Str(l["MeterName"]).Trim() : Str(l["MeterTypeCode"]);
            r["Item Code"] = Str(l["MeterTypeCode"]);
            r["Current Reading Date"] = l["ReadingDate"];
            r["Previous Reading"] = l["LastReading"];
            r["Current Reading"] = l["Reading"];
            r["Usage"] = l["Usage"];
            r["FOC"] = l["FOCQty"];
            r["Rebate %"] = l["RebatePct"];
            r["Billed Qty"] = l["BilledQty"];
            r["Rate"] = l["UnitPrice"];
            r["Min Charge"] = l["MinCharges"];
            r["Amount"] = l["Charge"];
            r["Bill Ref"] = "";
            r["Line For"] = LINE_THIS;
            r["Source"] = "Plug-in " + Str(l["Source"]).ToLowerInvariant();
            decimal waive = Dec(l["WaiveQty"]);
            r["Remark"] = waive > 0 ? "Waived " + waive.ToString("#,##0.###") + (Str(l["WaiveReason"]).Length > 0 ? " - " + Str(l["WaiveReason"]) : "") : "";
            r["Cancelled"] = Cancelled(l["Cancelled"]);
            usage.Rows.Add(r);
        }

        /// <summary>A reading on the machine that no invoice used yet (e.g. the opening reading the plug-in starts from).</summary>
        private static void AddUnbilledReading(DataTable usage, DataRow t)
        {
            DataRow r = usage.NewRow();
            r["Invoice No"] = "";
            r["Meter"] = Str(t["MeterTypeCode"]);
            r["Item Code"] = Str(t["MeterTypeCode"]);
            r["Current Reading Date"] = t["MeterTransDate"];
            r["Current Reading"] = t["MeterTransReading"];
            r["Bill Ref"] = "";
            r["Line For"] = LINE_THIS;
            r["Source"] = "Reading (not billed)";
            r["Remark"] = Str(t["Remark"]);
            r["Cancelled"] = "";
            usage.Rows.Add(r);
        }

        private static readonly Regex MONTH_RX = new Regex(@"\(\s*(\d+)\s*/\s*(\d+)\s*\)");

        private static void AddRental(DataTable rental, DataRow head, DataRow line, string lineFor)
        {
            DataRow r = rental.NewRow();
            r["DocKey"] = Convert.ToInt64(head["DocKey"]);
            r["Invoice No"] = Str(head["DocNo"]);
            r["Invoice Date"] = head["DocDate"];
            r["Created At"] = head["CreatedTimeStamp"];
            r["Rental Item"] = Str(line["ItemCode"]).Trim();
            string descr = Str(line["Description"]).Trim();
            r["Description"] = descr;
            Match m = MONTH_RX.Match(descr);
            if (m.Success)
            {
                r["Month"] = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                r["Of Months"] = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            r["Qty"] = Dec(line["Qty"]);
            r["Unit Price"] = Dec(line["UnitPrice"]);
            r["Amount"] = Dec(line["SubTotal"]);
            r["Billed To"] = Str(head["DebtorCode"]);
            r["Bill Ref"] = BillRef(Str(head["Description"]));
            r["Line For"] = lineFor;
            r["Cancelled"] = Cancelled(head["Cancelled"]);
            rental.Rows.Add(r);
        }

        // ───────────────────── header texts ─────────────────────

        private static string MachineSummary(DataRow m, Dictionary<long, string> foundBy)
        {
            int own = 0, group = 0, bySerial = 0, plugin = 0;
            foreach (string f in foundBy.Values)
            {
                if (f == "Service item") own++;
                else if (f == "Combined bill") group++;
                else if (f == "Serial no.") bySerial++;
                else plugin++;
            }
            string expiry = m["ExpiryDate"] == DBNull.Value ? "no expiry date" : Convert.ToDateTime(m["ExpiryDate"]).ToString("dd/MM/yyyy");
            StringBuilder s = new StringBuilder();
            s.Append("<b>" + Html(Str(m["ServiceItemNo"])) + "</b>   S/N <b>" + Html(Str(m["SerialNo"])) + "</b>   " +
                     Html(Str(m["MachineModel"])) + (Str(m["ModelDescription"]).Length > 0 ? " (" + Html(Str(m["ModelDescription"])) + ")" : "") +
                     "   |   " + Html(Str(m["DebtorCode"])) + "  " + Html(Str(m["DebtorName"])) +
                     "   |   Contract " + Html(Str(m["ContractNo"])) + "   |   Expiry " + expiry);
            if (Str(m["Location"]).Length > 0) s.Append("   |   " + Html(Str(m["Location"])));
            s.Append("\r\n<color=#6E6E6E>Invoices found: " + foundBy.Count + "  =  " + own + " by its service item no" +
                     (group > 0 ? ",  " + group + " combined bills of its group (the amounts are the whole group's)" : "") +
                     (bySerial > 0 ? ",  " + bySerial + " by its serial no. (the same machine under another CSSI / customer)" : "") +
                     (plugin > 0 ? ",  " + plugin + " billed by this plug-in" : "") + ".</color>");
            return s.ToString();
        }

        private string RentalSchedule(string contractBasis)
        {
            DataTable t = _db.GetDataTable(
                "SELECT MeterTypeCode, ISNULL(ChargesRate,0) AS Rate, RentalStartDate, ISNULL(RentalMonths,0) AS RentalMonths " +
                "FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + _itemKey + " AND (MeterRole = 'RENTAL' OR RentalStartDate IS NOT NULL) " +
                "ORDER BY ItemMeterKey", false);
            if (t.Rows.Count == 0) return "<color=#6E6E6E>No rental meter on this machine now. The lines below are the rental its invoices carried.</color>";
            string basis = contractBasis == "P" ? "billed in advance" : "billed in arrears";
            StringBuilder s = new StringBuilder("<b>Rental now:</b>");
            foreach (DataRow r in t.Rows)
            {
                s.Append("   " + Html(Str(r["MeterTypeCode"])) + "  RM " + Dec(r["Rate"]).ToString("#,##0.00") + " a month");
                int months = Convert.ToInt32(r["RentalMonths"]);
                if (r["RentalStartDate"] != DBNull.Value && months > 0)
                {
                    DateTime start = Convert.ToDateTime(r["RentalStartDate"]);
                    DateTime end = start.AddMonths(months).AddDays(-1);
                    DateTime today = DateTime.Today;
                    int n = (today.Year - start.Year) * 12 + today.Month - start.Month + 1;
                    s.Append(" x " + months + " months, " + start.ToString("dd/MM/yyyy") + " to " + end.ToString("dd/MM/yyyy") + " (" + basis + ")");
                    if (n < 1) s.Append(" - not started yet");
                    else if (n > months) s.Append(" - <color=#9C0006>ended</color>");
                    else s.Append(" - this month is month <b>" + n + "</b> of " + months);
                }
                s.Append(";");
            }
            return s.ToString().TrimEnd(';');
        }

        // ───────────────────── grids ─────────────────────

        private readonly Dictionary<GridView, AutoCount.XtraUtils.CustomizeGridLayout> _layouts = new Dictionary<GridView, AutoCount.XtraUtils.CustomizeGridLayout>();

        private void Bind(DevExpress.XtraGrid.GridControl grid, GridView view, string tab, DataTable t, object source, string countColumn)
        {
            grid.DataSource = source;
            view.FormatRules.Clear();
            view.PopulateColumns();
            if (view.Columns["DocKey"] != null) { view.Columns["DocKey"].Visible = false; view.Columns["DocKey"].OptionsColumn.ShowInCustomizationForm = false; }
            foreach (DevExpress.XtraGrid.Columns.GridColumn c in view.Columns)
            {
                Type type = t.Columns[c.FieldName].DataType;
                if (type == typeof(DateTime))
                {
                    bool withTime = c.FieldName.EndsWith("Reading Date") || c.FieldName == "Created At";
                    c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                    c.DisplayFormat.FormatString = withTime ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy";
                }
                else if (type == typeof(decimal))
                {
                    c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                    c.DisplayFormat.FormatString = Money(c.FieldName) ? "#,##0.00" : (c.FieldName == "Rate" ? "#,##0.0000##" : "#,##0.###");
                }
            }
            if (view.Columns[countColumn] != null)
            {
                view.Columns[countColumn].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Count;
                view.Columns[countColumn].SummaryItem.DisplayFormat = "{0:n0} rows";
            }
            AddSum(view, t, "Meter");
            AddSum(view, t, "Rental");
            AddSum(view, t, "Other");
            AddSum(view, t, "This Machine");
            AddSum(view, t, "Net Total");
            AddSum(view, t, "Tax");
            AddSum(view, t, "Total");
            AddSum(view, t, "Usage");
            AddSum(view, t, "Billed Qty");
            AddSum(view, t, "Amount");
            if (view.Columns["Cancelled"] != null)
            {
                DevExpress.XtraGrid.GridFormatRule rule = new DevExpress.XtraGrid.GridFormatRule();
                DevExpress.XtraEditors.FormatConditionRuleExpression ex = new DevExpress.XtraEditors.FormatConditionRuleExpression();
                ex.Expression = "[Cancelled] = 'YES'";
                ex.Appearance.ForeColor = COLOR_CANCELLED_FORE;
                ex.Appearance.Font = new System.Drawing.Font(view.Appearance.Row.Font ?? Control.DefaultFont, System.Drawing.FontStyle.Strikeout);
                ex.Appearance.Options.UseForeColor = true;
                ex.Appearance.Options.UseFont = true;
                rule.Rule = ex;
                rule.Column = view.Columns["Cancelled"];
                rule.ApplyToRow = true;
                rule.Name = "Cancelled";
                view.FormatRules.Add(rule);
            }
            view.BestFitColumns();
            if (view.Columns["Description"] != null && view.Columns["Description"].Width > 320) view.Columns["Description"].Width = 320;
            if (view.Columns["Remark"] != null && view.Columns["Remark"].Width > 320) view.Columns["Remark"].Width = 320;
            if (_layouts.ContainsKey(view)) return;   // the layout tools are attached once; a reload keeps them
            AutoCount.XtraUtils.CustomizeGridLayout gl = ContractCardInquiry_Form.NewLayout(LAYOUT_KEY + "." + tab, view);
            if (gl != null) _layouts[view] = gl;
        }

        /// <summary>A footer total - but not of the cancelled invoices (a cancelled invoice billed nothing).</summary>
        private static void AddSum(GridView view, DataTable t, string field)
        {
            DevExpress.XtraGrid.Columns.GridColumn c = view.Columns[field];
            if (c == null || !t.Columns.Contains(field) || t.Columns[field].DataType != typeof(decimal)) return;
            c.SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Custom;
            c.SummaryItem.DisplayFormat = Money(field) ? "{0:#,##0.00}" : "{0:#,##0.###}";
            c.SummaryItem.Tag = field;
        }

        private void View_CustomSummaryCalculate(object sender, DevExpress.Data.CustomSummaryEventArgs e)
        {
            GridView view = sender as GridView;
            DevExpress.XtraGrid.GridColumnSummaryItem item = e.Item as DevExpress.XtraGrid.GridColumnSummaryItem;
            if (view == null || item == null) return;
            if (e.SummaryProcess == DevExpress.Data.CustomSummaryProcess.Start) { e.TotalValue = 0m; return; }
            if (e.SummaryProcess != DevExpress.Data.CustomSummaryProcess.Calculate) return;
            if (Str(view.GetRowCellValue(e.RowHandle, "Cancelled")) == "YES") return;
            object v = e.FieldValue;
            if (v == null || v == DBNull.Value) return;
            e.TotalValue = (decimal)e.TotalValue + Convert.ToDecimal(v);
        }

        private static bool Money(string field)
        {
            return field == "Meter" || field == "Rental" || field == "Other" || field == "This Machine" || field == "Net Total" || field == "Tax" ||
                   field == "Total" || field == "Amount" || field == "Unit Price" || field == "Min Charge";
        }

        // ───────────────────── open the invoice ─────────────────────

        private void View_DoubleClick(object sender, EventArgs e)
        {
            GridView view = sender as GridView;
            if (view == null) return;
            DevExpress.XtraGrid.Views.Grid.ViewInfo.GridHitInfo hit = view.CalcHitInfo(view.GridControl.PointToClient(Control.MousePosition));
            if (hit.InRow && hit.RowHandle >= 0) OpenInvoice(view);
        }

        private void BtnOpenInvoice_Click(object sender, EventArgs e)
        {
            GridView view = TabMain.SelectedTabPage == TabUsage ? GridViewUsage
                          : TabMain.SelectedTabPage == TabRental ? GridViewRental : GridViewInvoices;
            OpenInvoice(view);
        }

        private void OpenInvoice(GridView view)
        {
            int rh = view.FocusedRowHandle;
            if (rh < 0) return;
            DataRow r = view.GetDataRow(rh);
            if (r == null) return;
            if (r["DocKey"] == DBNull.Value)
            {
                XtraMessageBox.Show("This row has no invoice - it is a meter reading that was not billed yet.", "Open Invoice");
                return;
            }
            try
            {
                long docKey = Convert.ToInt64(r["DocKey"]);
                AutoCount.Invoicing.Sales.Invoice.InvoiceCommand cmd =
                    AutoCount.Invoicing.Sales.Invoice.InvoiceCommand.Create(UserSession.CurrentUserSession, _db);
                // View, the way AutoCount opens a document from a list: its own Edit button unlocks it.
                AutoCount.Invoicing.Sales.Invoice.Invoice doc = cmd.View(docKey);
                if (doc == null)
                {
                    XtraMessageBox.Show("Invoice not found - it may have been deleted.", "Open Invoice");
                    return;
                }
                using (AutoCount.Invoicing.Sales.Invoice.FormInvoiceEntry f = new AutoCount.Invoicing.Sales.Invoice.FormInvoiceEntry(doc))
                {
                    f.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Open invoice failed:\r\n" + ex.Message, "Open Invoice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnClose_Click(object sender, EventArgs e) { Close(); }

        private void Form_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
        }

        // ───────────────────── small helpers ─────────────────────

        /// <summary>"CSSI 00002504.01" → "CSSI 00002504"; a number without a numeric suffix stays as it is.</summary>
        private static string GroupOf(string serviceItemNo)
        {
            int dot = serviceItemNo.LastIndexOf('.');
            if (dot <= 0 || dot == serviceItemNo.Length - 1) return serviceItemNo;
            string suffix = serviceItemNo.Substring(dot + 1);
            foreach (char ch in suffix) if (!char.IsDigit(ch)) return serviceItemNo;
            return serviceItemNo.Substring(0, dot);
        }

        /// <summary>The text inside the header's [ ]: "Billing- [CSSI 00002281.C]" → "CSSI 00002281.C".</summary>
        private static string BillRef(string description)
        {
            int a = description.IndexOf('[');
            if (a < 0) return "";
            int b = description.IndexOf(']', a + 1);
            return b > a ? description.Substring(a + 1, b - a - 1).Trim() : "";
        }

        private static readonly string[] MASTER_DATE_FORMATS = { "d MMM yyyy h:mm:ss tt", "dd MMM yyyy h:mm:ss tt", "d MMM yyyy H:mm:ss", "d MMM yyyy" };

        /// <summary>Master's "28 Sep 2026 12:34:38 pm"; else its short "20260928"; else nothing.</summary>
        private static object MasterDate(string full, string shortDate)
        {
            DateTime d;
            if (DateTime.TryParseExact(full.ToUpperInvariant().Replace("SEPT", "SEP"), MASTER_DATE_FORMATS, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces, out d)) return d;
            if (DateTime.TryParseExact(shortDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return DBNull.Value;
        }

        private static bool TryDec(string s, out decimal d)
        {
            return decimal.TryParse((s ?? "").Replace(",", "").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out d);
        }

        private static void SetDec(DataRow r, string col, string s)
        {
            decimal d;
            if (TryDec(s, out d)) r[col] = d;
        }

        private static DataTable Sorted(DataTable t, string sort)
        {
            t.DefaultView.Sort = sort;
            return t.DefaultView.ToTable();
        }

        private static string KeyList(IEnumerable<long> keys)
        {
            StringBuilder s = new StringBuilder();
            foreach (long k in keys) { if (s.Length > 0) s.Append(','); s.Append(k.ToString(CultureInfo.InvariantCulture)); }
            return s.ToString();
        }

        /// <summary>For LIKE: quotes doubled, and [ % _ taken literally.</summary>
        private static string Like(string s)
        {
            return s.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        }

        private static string Cancelled(object v) { return Str(v) == "T" ? "YES" : ""; }
        private static string Str(object v) { return v == null || v == DBNull.Value ? "" : Convert.ToString(v); }
        private static decimal Dec(object v) { return v == null || v == DBNull.Value ? 0m : Convert.ToDecimal(v); }
        /// <summary>For the HTML labels: no stray tag can come from data ("&amp;" is shown as typed, UseMnemonic is off).</summary>
        private static string Html(string s) { return s.Replace("<", "(").Replace(">", ")"); }
    }
}
