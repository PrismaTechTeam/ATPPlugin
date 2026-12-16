using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// "Master Search" (user 16/12/2026: "the inquiry must be powerful - how many invoices a month, to which customer ...
    /// the customer wants to know everything: a kind of master search"; "amount not needed - an overall picture of all
    /// my data now"). One month + one search box over everything the plug-in holds:
    ///   - Invoices to make: what the Meter Invoice Run would make for the month (ScpInvoiceRun.LoadRows(showAll) +
    ///     BuildItems - the same list the run screen counts), with its status (Invoiced / Ready / readings missing / overdue)
    ///   - Invoices issued: the book's meter / rental invoices dated in the month (Master's MR... and the plug-in's own)
    ///   - Customers / Contracts / Machines: counts, dates, status, consolidation
    /// The search box filters every tab at once (customer code / name, contract, CSSI, serial, model, location, invoice no).
    /// Double-click: an invoice / contract row opens the contract, a machine row its transactions, a customer row shows
    /// its contracts. Read-only: nothing on this screen writes to the book. No amounts, on purpose.
    /// </summary>
    [AutoCount.PlugIn.MenuItem("Master Search",
    ParentMenuCaption = "Inquiry", MenuOrder = 5, ParentMenuOrder = 700, ShowAsDialog = false)]
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public class MasterSearch_Form : XtraForm
    {
        private const string LAYOUT_KEY = "SCP_MASTER_SEARCH";
        private readonly DBSetting _db;

        private ComboBoxEdit _month;
        private TextEdit _search;
        private SimpleButton _go;
        private LabelControl _summary;
        private XtraTabControl _tabs;
        private readonly Dictionary<string, GridView> _views = new Dictionary<string, GridView>();
        private readonly Dictionary<string, DataTable> _tables = new Dictionary<string, DataTable>();
        private readonly Dictionary<string, XtraTabPage> _pages = new Dictionary<string, XtraTabPage>();
        private readonly Dictionary<string, string> _titles = new Dictionary<string, string>();

        public MasterSearch_Form() { Build(); }
        public MasterSearch_Form(DBSetting dbSetting) : this() { _db = dbSetting; }
        public MasterSearch_Form(UserSession userSession) : this() { _db = userSession != null ? userSession.DBSetting : null; }

        // ───────────────────── screen ─────────────────────

        private void Build()
        {
            Text = "Master Search";
            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.F5) { Run(); e.Handled = true; } };

            PanelControl top = new PanelControl { Dock = DockStyle.Top, Height = 74 };
            LabelControl lm = new LabelControl { Text = "Month", Location = new Point(12, 14) };
            _month = new ComboBoxEdit { Location = new Point(60, 10), Width = 110 };
            _month.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            DateTime m0 = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            for (int i = -12; i <= 6; i++) _month.Properties.Items.Add(m0.AddMonths(i).ToString("MMM yyyy", CultureInfo.InvariantCulture));
            _month.SelectedIndex = 12;
            LabelControl ls = new LabelControl { Text = "Search", Location = new Point(190, 14) };
            _search = new TextEdit { Location = new Point(240, 10), Width = 360 };
            _search.Properties.NullValuePrompt = "customer / contract / CSSI / serial / model / location / invoice no";
            _search.Properties.NullValuePromptShowForEmptyValue = true;
            _search.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { ApplySearch(); e.Handled = true; } };
            _search.EditValueChanged += delegate { ApplySearch(); };
            _go = new SimpleButton { Text = "Load (F5)", Location = new Point(612, 8), Width = 100, Height = 26 };
            _go.Click += delegate { Run(); };
            LabelControl hint = new LabelControl
            {
                Text = "Double-click: invoice / contract -> open the contract · machine -> its transactions · customer -> its contracts. " +
                       "Right-click a column header to export / print.",
                Location = new Point(724, 14),
                ForeColor = Color.DimGray
            };
            _summary = new LabelControl
            {
                Location = new Point(12, 44),
                AutoSizeMode = LabelAutoSizeMode.None,
                Width = 1600,
                Height = 22
            };
            _summary.Appearance.Font = new Font(_summary.Appearance.Font, FontStyle.Bold);
            top.Controls.AddRange(new Control[] { lm, _month, ls, _search, _go, hint, _summary });

            _tabs = new XtraTabControl { Dock = DockStyle.Fill };
            AddTab("Invoices", "Invoices to make");
            AddTab("Issued", "Invoices issued");
            AddTab("Customers", "Customers");
            AddTab("Contracts", "Contracts");
            AddTab("Machines", "Machines");

            Controls.Add(_tabs);
            Controls.Add(top);
            Size = new Size(1400, 800);
            Shown += delegate { Run(); };
        }

        private void AddTab(string key, string title)
        {
            XtraTabPage page = new XtraTabPage { Text = title };
            GridControl grid = new GridControl { Dock = DockStyle.Fill };
            GridView view = new GridView(grid);
            grid.MainView = view;
            grid.ViewCollection.Add(view);
            view.OptionsBehavior.Editable = false;
            view.OptionsView.ShowAutoFilterRow = true;
            view.OptionsView.ColumnAutoWidth = false;
            view.OptionsView.ShowFooter = true;
            view.OptionsView.ShowGroupPanel = true;
            view.OptionsSelection.EnableAppearanceFocusedCell = false;
            view.DoubleClick += delegate { DoubleClicked(key); };
            page.Controls.Add(grid);
            _tabs.TabPages.Add(page);
            _views[key] = view;
            _pages[key] = page;
            _titles[key] = title;
        }

        // ───────────────────── data ─────────────────────

        private DateTime MonthStart
        {
            get
            {
                DateTime d;
                return DateTime.TryParseExact(_month.Text, "MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                    ? d : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            }
        }

        private void Run()
        {
            if (_db == null) return;
            Cursor = Cursors.WaitCursor;
            string invoiceNote = "";
            try
            {
                DateTime m = MonthStart;
                DataTable contracts = _db.GetDataTable(ContractSql(), false);
                DataTable machines = _db.GetDataTable(MachineSql(), false);
                DataTable issued = _db.GetDataTable(IssuedSql(m), false);
                DataTable invoices = InvoiceTable();
                try { FillInvoices(invoices, m); }
                catch (Exception ex) { invoiceNote = "  (invoices to make: could not be worked out - " + ex.Message + ")"; }

                // per contract: how many invoices the run makes this month
                Dictionary<long, int> invByContract = new Dictionary<long, int>();
                foreach (DataRow r in invoices.Rows)
                    foreach (string k in Convert.ToString(r["ContractKeys"]).Split(','))
                    {
                        long ck;
                        if (long.TryParse(k, out ck)) invByContract[ck] = (invByContract.ContainsKey(ck) ? invByContract[ck] : 0) + 1;
                    }
                contracts.Columns.Add("InvoicesThisMonth", typeof(int));
                foreach (DataRow r in contracts.Rows)
                {
                    long ck = Convert.ToInt64(r["ContractKey"]);
                    r["InvoicesThisMonth"] = invByContract.ContainsKey(ck) ? invByContract[ck] : 0;
                }
                DataTable customers = CustomerTable(contracts, machines, invoices, issued);

                Show("Invoices", invoices, new string[] { "ContractKey", "ContractKeys", "ConsolKey" });
                Show("Issued", issued, new string[] { "DocKey" });
                Show("Customers", customers, new string[0]);
                Show("Contracts", contracts, new string[] { "ContractKey" });
                Show("Machines", machines, new string[] { "ItemKey", "ContractKey" });
                ApplySearch();
                Summary(m, customers, contracts, machines, invoices, issued, invoiceNote);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Master Search failed:\r\n" + ex.Message, "Master Search", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }

        private const string ACTIVE_I = "ISNULL(i.Inactive,'N') <> 'Y' AND ISNULL(c.Inactive,'N') <> 'Y'";
        private const string CONSOL_OF_ITEM =
            "ISNULL((SELECT TOP 1 rc.ConsolCode + ' ' + ISNULL(rc.ConsolName,'') FROM dbo.zSCP2_RentalConsolItem ci " +
            "JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey WHERE ci.ItemKey = i.ItemKey AND rc.Active = 'Y'),'')";

        private static string ContractSql()
        {
            return
                "SELECT c.ContractKey, c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS Customer, ISNULL(c.Description,'') AS Description, " +
                "  ISNULL(c.ContractTypeCode,'') AS ContractType, " +
                "  CASE WHEN ISNULL(c.Inactive,'N') = 'Y' THEN 'Inactive' ELSE 'Active' END AS Status, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = c.ContractKey AND ISNULL(i.Inactive,'N') <> 'Y') AS ActiveMachines, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = c.ContractKey) AS Machines, " +
                "  c.ServiceStartDate AS StartDate, c.ServiceExpiryDate AS ExpiryDate, " +
                "  DATEDIFF(day, CAST(GETDATE() AS date), c.ServiceExpiryDate) AS DaysLeft, " +
                "  c.BillingDay, ISNULL(c.ReferenceNo,'') AS RefNo, " +
                "  ISNULL((SELECT TOP 1 rc.ConsolCode + ' ' + ISNULL(rc.ConsolName,'') FROM dbo.zSCP2_RentalConsolItem ci " +
                "          JOIN dbo.zSCP2_RentalConsol rc ON rc.ConsolKey = ci.ConsolKey JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey " +
                "          WHERE i.ContractKey = c.ContractKey AND rc.Active = 'Y'),'') AS RentalConsolidation, " +
                "  c.InactiveDate, ISNULL(c.InactiveReason,'') AS InactiveReason " +
                "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode ORDER BY c.DebtorCode, c.ContractNo";
        }

        private static string MachineSql()
        {
            return
                "SELECT i.ItemKey, c.ContractKey, c.DebtorCode, ISNULL(d.CompanyName,'') AS Customer, c.ContractNo, i.ServiceItemNo, " +
                "  ISNULL(i.SerialNumber,'') AS SerialNo, ISNULL(i.ItemCode,'') AS Model, ISNULL(i.Description,'') AS Location, " +
                "  CASE WHEN " + ACTIVE_I + " THEN 'Active' ELSE 'Inactive' END AS Status, " +
                "  ISNULL(i.ServiceStartDate, c.ServiceStartDate) AS StartDate, ISNULL(i.ServiceExpiryDate, c.ServiceExpiryDate) AS ExpiryDate, " +
                "  DATEDIFF(day, CAST(GETDATE() AS date), ISNULL(i.ServiceExpiryDate, c.ServiceExpiryDate)) AS DaysLeft, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey AND UPPER(ISNULL(m.MeterRole,'')) = 'RENTAL') AS Rentals, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey AND UPPER(ISNULL(m.MeterRole,'')) <> 'RENTAL') AS Meters, " +
                "  (SELECT MAX(t.MeterTransDate) FROM dbo.zSCP_MeterTrans t WHERE t.ServiceItemKey = i.ItemKey) AS LastReading, " +
                "  " + CONSOL_OF_ITEM + " AS RentalConsolidation, ISNULL(NULLIF(i.ReferenceNo,''), c.ReferenceNo) AS RefNo " +
                "FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode ORDER BY c.DebtorCode, c.ContractNo, i.Pos, i.ServiceItemNo";
        }

        /// <summary>The book's meter / rental invoices dated in the month: Master Accounting's (MRyymm.nnnn, synced) and
        /// the plug-in's own (an invoice a meter reading or a meter entry points at). Cancelled ones left out.</summary>
        private static string IssuedSql(DateTime m)
        {
            string from = m.ToString("yyyy-MM-dd"), to = m.AddMonths(1).ToString("yyyy-MM-dd");
            return
                "SELECT h.DocKey, h.DocNo, h.DocDate, h.DebtorCode, ISNULL(d.CompanyName, ISNULL(h.DebtorName,'')) AS Customer, " +
                "  CAST(ISNULL(h.Description,'') AS nvarchar(400)) AS Description, ISNULL(h.Ref,'') AS Ref, " +
                "  CASE WHEN h.DocNo LIKE 'MR%' THEN 'Master Accounting' ELSE 'Plug-in' END AS MadeBy " +
                "FROM dbo.IV h LEFT JOIN dbo.Debtor d ON d.AccNo = h.DebtorCode " +
                "WHERE ISNULL(h.Cancelled,'F') <> 'T' AND h.DocDate >= '" + from + "' AND h.DocDate < '" + to + "' " +
                "  AND (h.DocNo LIKE 'MR%' " +
                "       OR EXISTS (SELECT 1 FROM dbo.zSCP_MeterTrans t WHERE t.SalesInvoiceDocKey = h.DocKey) " +
                "       OR EXISTS (SELECT 1 FROM dbo.zSCP2_MeterEntry e WHERE e.InvoicedDocKey = h.DocKey)) " +
                "ORDER BY h.DocDate, h.DocNo";
        }

        private static DataTable InvoiceTable()
        {
            DataTable t = new DataTable("Invoices");
            t.Columns.Add("DebtorCode", typeof(string));
            t.Columns.Add("Customer", typeof(string));
            t.Columns.Add("Invoice", typeof(string));
            t.Columns.Add("Kind", typeof(string));
            t.Columns.Add("Detail", typeof(string));
            t.Columns.Add("Machines", typeof(int));
            t.Columns.Add("BillingDate", typeof(DateTime));
            t.Columns.Add("Status", typeof(string));
            t.Columns.Add("InvoiceNo", typeof(string));
            t.Columns.Add("Readings", typeof(string));
            t.Columns.Add("ContractKey", typeof(long));
            t.Columns.Add("ContractKeys", typeof(string));
            t.Columns.Add("ConsolKey", typeof(long));
            return t;
        }

        /// <summary>The Meter Invoice Run's own list for the whole month (every billing day), one row per invoice.</summary>
        private void FillInvoices(DataTable t, DateTime m)
        {
            Dictionary<string, List<decimal[]>> ladders;
            DataTable rows = ScpInvoiceRun.LoadRows(_db, m.Year, m.Month, DateTime.DaysInMonth(m.Year, m.Month), true, "", out ladders);
            List<InvoiceRunItem> items = ScpInvoiceRun.BuildItems(rows, ScpInvoiceRun.GroupingMode(_db), m.Year, m.Month);
            foreach (InvoiceRunItem it in items)
            {
                DataRow r = t.NewRow();
                r["DebtorCode"] = it.DebtorCode;
                string cust = it.Customer ?? "";
                if (cust.StartsWith(it.DebtorCode + " - ", StringComparison.Ordinal)) cust = cust.Substring(it.DebtorCode.Length + 3);
                r["Customer"] = cust;
                r["Invoice"] = it.ConsolKey > 0 ? it.ContractNo + " (" + it.ConsolName + ")" : it.ContractNo;
                r["Kind"] = it.ConsolKey > 0 ? "Rental (consolidated)" : it.Kind;
                r["Detail"] = it.Detail;
                r["Machines"] = it.Machines.Count;
                if (it.Due != DateTime.MaxValue) r["BillingDate"] = it.Due;
                r["Status"] = it.StatusText;
                r["InvoiceNo"] = it.InvoicedDocNo;
                r["Readings"] = it.MetersTotal > 0 ? it.MetersRead + " / " + it.MetersTotal : "";
                r["ContractKey"] = it.ContractKey;
                r["ContractKeys"] = string.Join(",", new List<long>(it.Contracts).ConvertAll(delegate (long k) { return k.ToString(); }).ToArray());
                r["ConsolKey"] = it.ConsolKey;
                t.Rows.Add(r);
            }
            t.DefaultView.Sort = "DebtorCode, Invoice";
        }

        private static DataTable CustomerTable(DataTable contracts, DataTable machines, DataTable invoices, DataTable issued)
        {
            DataTable t = new DataTable("Customers");
            t.Columns.Add("DebtorCode", typeof(string));
            t.Columns.Add("Customer", typeof(string));
            t.Columns.Add("ActiveContracts", typeof(int));
            t.Columns.Add("Contracts", typeof(int));
            t.Columns.Add("ActiveMachines", typeof(int));
            t.Columns.Add("Machines", typeof(int));
            t.Columns.Add("InvoicesToMake", typeof(int));
            t.Columns.Add("InvoicesIssued", typeof(int));
            t.Columns.Add("NextExpiry", typeof(DateTime));
            t.Columns.Add("ExpiredButActive", typeof(int));
            Dictionary<string, DataRow> by = new Dictionary<string, DataRow>(StringComparer.OrdinalIgnoreCase);
            Func<string, string, DataRow> get = delegate (string code, string name)
            {
                DataRow r;
                if (!by.TryGetValue(code, out r))
                {
                    r = t.NewRow();
                    r["DebtorCode"] = code; r["Customer"] = name;
                    foreach (string c in new string[] { "ActiveContracts", "Contracts", "ActiveMachines", "Machines", "InvoicesToMake", "InvoicesIssued", "ExpiredButActive" }) r[c] = 0;
                    t.Rows.Add(r); by[code] = r;
                }
                return r;
            };
            foreach (DataRow c in contracts.Rows)
            {
                DataRow r = get(Convert.ToString(c["DebtorCode"]), Convert.ToString(c["Customer"]));
                r["Contracts"] = (int)r["Contracts"] + 1;
                if (Convert.ToString(c["Status"]) == "Active") r["ActiveContracts"] = (int)r["ActiveContracts"] + 1;
            }
            DateTime today = DateTime.Today;
            foreach (DataRow m in machines.Rows)
            {
                DataRow r = get(Convert.ToString(m["DebtorCode"]), Convert.ToString(m["Customer"]));
                r["Machines"] = (int)r["Machines"] + 1;
                if (Convert.ToString(m["Status"]) != "Active") continue;
                r["ActiveMachines"] = (int)r["ActiveMachines"] + 1;
                if (m["ExpiryDate"] is DateTime)
                {
                    DateTime x = (DateTime)m["ExpiryDate"];
                    if (x < today) r["ExpiredButActive"] = (int)r["ExpiredButActive"] + 1;
                    else if (!(r["NextExpiry"] is DateTime) || x < (DateTime)r["NextExpiry"]) r["NextExpiry"] = x;
                }
            }
            foreach (DataRow i in invoices.Rows)
            {
                DataRow r = get(Convert.ToString(i["DebtorCode"]), Convert.ToString(i["Customer"]));
                r["InvoicesToMake"] = (int)r["InvoicesToMake"] + 1;
            }
            foreach (DataRow i in issued.Rows)
            {
                string code = Convert.ToString(i["DebtorCode"]);
                if (!by.ContainsKey(code)) continue;          // only the plug-in's customers
                by[code]["InvoicesIssued"] = (int)by[code]["InvoicesIssued"] + 1;
            }
            t.DefaultView.Sort = "DebtorCode";
            return t;
        }

        // ───────────────────── grids ─────────────────────

        private static readonly Dictionary<string, string> CAPTION = new Dictionary<string, string>
        {
            { "DebtorCode", "Debtor Code" }, { "ContractNo", "Contract No" }, { "ServiceItemNo", "Service Item No (CSSI)" },
            { "SerialNo", "Serial No" }, { "StartDate", "Start" }, { "ExpiryDate", "Expiry" }, { "DaysLeft", "Days Left" },
            { "ContractType", "Contract Type" }, { "ActiveMachines", "Active Machines" }, { "BillingDay", "Billing Day" },
            { "RefNo", "Ref No" }, { "RentalConsolidation", "Rental Consolidation" }, { "InactiveDate", "Inactive Date" },
            { "InactiveReason", "Inactive Reason" }, { "InvoicesThisMonth", "Invoices This Month" }, { "LastReading", "Last Reading" },
            { "DocNo", "Invoice No" }, { "DocDate", "Date" }, { "MadeBy", "Made By" }, { "BillingDate", "Billing Date" },
            { "InvoiceNo", "Invoice No" }, { "Readings", "Readings (read / meters)" }, { "ActiveContracts", "Active Contracts" },
            { "InvoicesToMake", "Invoices To Make" }, { "InvoicesIssued", "Invoices Issued" }, { "NextExpiry", "Next Expiry" },
            { "ExpiredButActive", "Expired But Active" }
        };

        private void Show(string key, DataTable data, string[] hidden)
        {
            data.Columns.Add("Find", typeof(string));
            foreach (DataRow r in data.Rows)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (DataColumn c in data.Columns)
                    if (c.DataType == typeof(string) && c.ColumnName != "Find") sb.Append(Convert.ToString(r[c])).Append('|');
                r["Find"] = sb.ToString().ToUpperInvariant();
            }
            _tables[key] = data;
            GridView v = _views[key];
            GridControl g = v.GridControl;
            bool first = v.Columns.Count == 0;
            g.DataSource = data.DefaultView;
            if (first)
            {
                v.PopulateColumns();
                foreach (GridColumn c in v.Columns)
                {
                    string cap;
                    c.Caption = CAPTION.TryGetValue(c.FieldName, out cap) ? cap : c.FieldName;
                    if (c.ColumnType == typeof(DateTime)) { c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime; c.DisplayFormat.FormatString = "dd/MM/yyyy"; }
                }
                foreach (string h in hidden) if (v.Columns[h] != null) v.Columns[h].Visible = false;
                if (v.Columns["Find"] != null) v.Columns["Find"].Visible = false;
                GridColumn lead = v.VisibleColumns.Count > 0 ? v.VisibleColumns[0] : null;
                if (lead != null) lead.Summary.Add(DevExpress.Data.SummaryItemType.Count, lead.FieldName, "{0:n0} rows");
                v.BestFitColumns();
                foreach (GridColumn c in v.Columns) if (c.Width > 320) c.Width = 320;
                if (key == "Machines" || key == "Contracts" || key == "Customers")
                    v.RowStyle += RowStyle;
                ContractCardInquiry_Form.NewLayout(LAYOUT_KEY + "." + key, v);
            }
        }

        /// <summary>Same colours as the Contract Card Inquiry: red = past expiry but still active, amber = expiring within a month, grey = inactive.</summary>
        private void RowStyle(object sender, RowStyleEventArgs e)
        {
            GridView v = sender as GridView;
            if (v == null || e.RowHandle < 0) return;
            DataRow r = v.GetDataRow(e.RowHandle);
            if (r == null) return;
            if (r.Table.Columns.Contains("Status") && Convert.ToString(r["Status"]) == "Inactive") { e.Appearance.ForeColor = Color.Gray; return; }
            if (r.Table.Columns.Contains("ExpiredButActive") && Convert.ToInt32(r["ExpiredButActive"]) > 0) { e.Appearance.BackColor = Color.MistyRose; return; }
            if (!r.Table.Columns.Contains("DaysLeft") || r["DaysLeft"] == DBNull.Value) return;
            int left = Convert.ToInt32(r["DaysLeft"]);
            if (left < 0) e.Appearance.BackColor = Color.MistyRose;
            else if (left <= 31) e.Appearance.BackColor = Color.LemonChiffon;
        }

        private void ApplySearch()
        {
            string s = (_search.Text ?? "").Trim().ToUpperInvariant().Replace("[", "[[]").Replace("*", "[*]").Replace("%", "[%]").Replace("'", "''");
            string f = s.Length == 0 ? "" : "Find LIKE '%" + s + "%'";
            foreach (KeyValuePair<string, DataTable> kv in _tables)
            {
                kv.Value.DefaultView.RowFilter = f;
                _pages[kv.Key].Text = _titles[kv.Key] + " (" + kv.Value.DefaultView.Count.ToString("n0") + ")";
            }
        }

        private void Summary(DateTime m, DataTable customers, DataTable contracts, DataTable machines, DataTable invoices, DataTable issued, string note)
        {
            int activeC = 0, activeM = 0, expiring = 0, expiredActive = 0, invoiced = 0, ready = 0, waiting = 0, overdue = 0;
            foreach (DataRow r in contracts.Rows) if (Convert.ToString(r["Status"]) == "Active") activeC++;
            foreach (DataRow r in machines.Rows)
            {
                if (Convert.ToString(r["Status"]) != "Active") continue;
                activeM++;
                if (r["DaysLeft"] == DBNull.Value) continue;
                int left = Convert.ToInt32(r["DaysLeft"]);
                if (left < 0) expiredActive++; else if (left <= 31) expiring++;
            }
            foreach (DataRow r in invoices.Rows)
            {
                string st = Convert.ToString(r["Status"]);
                if (st.StartsWith("Invoiced", StringComparison.Ordinal)) invoiced++;
                else if (st.StartsWith("Overdue", StringComparison.Ordinal)) overdue++;
                else if (st.StartsWith("Ready", StringComparison.Ordinal)) ready++;
                else waiting++;
            }
            int custIssued = 0;
            foreach (DataRow r in customers.Rows) if (Convert.ToInt32(r["InvoicesIssued"]) > 0) custIssued++;
            _summary.Text = m.ToString("MMM yyyy", CultureInfo.InvariantCulture) + ":  invoices to make " + invoices.Rows.Count.ToString("n0") +
                " (invoiced " + invoiced + " · ready " + ready + " · waiting " + waiting + " · overdue " + overdue + ")   ·   issued " +
                issued.Rows.Count.ToString("n0") + " to " + custIssued + " customers   ·   customers " + customers.Rows.Count.ToString("n0") +
                "   ·   contracts " + contracts.Rows.Count.ToString("n0") + " (active " + activeC.ToString("n0") + ")   ·   machines " +
                machines.Rows.Count.ToString("n0") + " (active " + activeM.ToString("n0") + ", expiring in a month " + expiring +
                ", expired but active " + expiredActive + ")" + note;
        }

        // ───────────────────── double-click ─────────────────────

        private void DoubleClicked(string key)
        {
            GridView v = _views[key];
            DataRow r = v.FocusedRowHandle >= 0 ? v.GetDataRow(v.FocusedRowHandle) : null;
            if (r == null || _db == null) return;
            try
            {
                if (key == "Machines")
                {
                    using (MachineTransactions_Form f = new MachineTransactions_Form(_db, Convert.ToInt64(r["ItemKey"]))) f.ShowDialog(this);
                }
                else if (key == "Contracts" || (key == "Invoices" && r["ContractKey"] != DBNull.Value && Convert.ToInt64(r["ContractKey"]) > 0))
                {
                    new zSCP2_Contract_Form(_db, Convert.ToInt64(r["ContractKey"])).Show(this);
                }
                else if (key == "Customers" || key == "Issued" || key == "Invoices")
                {
                    _search.Text = Convert.ToString(r["DebtorCode"]);
                    _tabs.SelectedTabPage = _pages["Contracts"];
                }
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show(ex.Message, "Master Search", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
