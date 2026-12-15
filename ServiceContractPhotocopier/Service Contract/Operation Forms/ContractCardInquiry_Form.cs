using System;
using System.Data;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// "Contract card" — like AutoCount's Stock Card, but for service contracts (user 09/12/2026):
    /// filter by customer (and/or contract, or free text), get one row per machine (zSCP2_Item) with
    /// its model, serial, the DO that delivered it, contract no and expiry; the tabs below show the
    /// related data of the selected machine — meters, customer history, every document its serial
    /// number went through (DO / invoice / GRN / stock), and its meter billing.
    /// Read-only: nothing on this screen writes to the book.
    /// </summary>
    [AutoCount.PlugIn.MenuItem("Contract Card Inquiry",
    ParentMenuCaption = "Inquiry", MenuOrder = 15, ParentMenuOrder = 700, ShowAsDialog = false)]
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public partial class ContractCardInquiry_Form : XtraForm
    {
        private DBSetting _dbSetting;
        private DataTable _machines;
        private DataTable _contracts;

        public ContractCardInquiry_Form()
        {
            InitializeComponent();
            try { this.PanelHeaderTop.HintCtrl.Visible = false; } catch { }
        }

        public ContractCardInquiry_Form(DBSetting dbSetting) : this()
        {
            _dbSetting = dbSetting;
            InitDefaults();
        }

        public ContractCardInquiry_Form(UserSession userSession) : this()
        {
            _dbSetting = userSession != null ? userSession.DBSetting : null;
            InitDefaults();
        }

        private void InitDefaults()
        {
            LoadLookups();
            GridMachine.DataSource = null;
            PrepareMachineGrid();
            UpdateLegend();
            LoadDoubleClickChoice();
        }

        // ───────────────────── AutoCount grid tools (user 11/12/2026: "all the gridview features from the AutoCount gridcontrol") ─────────────────────
        // AutoCount's own CustomizeGridLayout, as on its own inquiry screens: right-click a column header for
        // Export to Excel (xlsx / xls) / PDF / RTF / HTML / Text / XML, Print Grid, Column Chooser, Set Column Caption,
        // Auto Width, Auto Filter, Expand / Collapse All, Save / Load / Reset Layout and the Layout Manager
        // (layouts live in dbo.Layout / dbo.LayoutUsers like AutoCount's). The constructor restores the user's
        // assigned layout and takes the grid as it is then as the "Reset Layout" default - so each grid gets it
        // once its columns exist.

        private const string LAYOUT_KEY = "SCP_CONTRACT_CARD";   // dbo.Layout.FormName; the tabs add ".Meters" etc.
        private AutoCount.XtraUtils.CustomizeGridLayout _layoutMachine;
        private readonly System.Collections.Generic.Dictionary<GridView, AutoCount.XtraUtils.CustomizeGridLayout> _layoutDetail =
            new System.Collections.Generic.Dictionary<GridView, AutoCount.XtraUtils.CustomizeGridLayout>();

        internal static AutoCount.XtraUtils.CustomizeGridLayout NewLayout(string key, GridView view)
        {
            try
            {
                UserSession us = UserSession.CurrentUserSession;
                if (us == null) return null;
                AutoCount.XtraUtils.CustomizeGridLayout gl = new AutoCount.XtraUtils.CustomizeGridLayout(us, key, view);
                // A read-only inquiry: every user gets the layout / column / export / print menu here
                // (the native SYS_BHV_* rights default to admin-ish groups only) - same as the plug-in's other screens.
                gl.GetAccessRightSetting +=
                    new AutoCount.XtraUtils.GetCustomizeGridLayoutAccessRightSettingEventHandler(delegate
                    {
                        AutoCount.XtraUtils.CustomizeGridLayoutAccessRightSetting a =
                            new AutoCount.XtraUtils.CustomizeGridLayoutAccessRightSetting();
                        a.AllowCustomizeGridLayout = true;
                        a.AllowColumnChooser = true;
                        a.AllowColumnCaption = true;
                        a.AllowExportGridContent = true;
                        a.AllowPrintGridContent = true;
                        return a;
                    });
                return gl;
            }
            catch { return null; }   // layout plumbing must never break the screen
        }

        /// <summary>The machine grid gets its columns at once (an empty result), so the layout tools work before the first Inquiry.</summary>
        private void PrepareMachineGrid()
        {
            if (_dbSetting == null) return;
            try
            {
                DataTable schema = _dbSetting.GetDataTable(MachineSql("1 = 0"), false);
                GridMachine.DataSource = schema;
                ConfigureMachineGrid();
                if (_layoutMachine == null) _layoutMachine = NewLayout(LAYOUT_KEY, GridViewMachine);
            }
            catch { }
        }

        // ───────────────────── filter pickers ─────────────────────

        private void LoadLookups()
        {
            if (_dbSetting == null) return;
            try
            {
                DataTable deb = _dbSetting.GetDataTable(
                    "SELECT DISTINCT c.DebtorCode, ISNULL(d.CompanyName,'') AS CompanyName " +
                    "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode " +
                    "WHERE ISNULL(c.DebtorCode,'') <> '' ORDER BY c.DebtorCode", false);
                BindDebtor(SluDebtorFrom, SluDebtorFromView, deb);
                BindDebtor(SluDebtorTo, SluDebtorToView, deb.Copy());
            }
            catch { }
            try
            {
                _contracts = _dbSetting.GetDataTable(
                    "SELECT c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS CompanyName, ISNULL(c.Description,'') AS Description " +
                    "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode ORDER BY c.ContractNo", false);
                BindContract();
            }
            catch { }
            SluDebtorFrom.EditValueChanged += new EventHandler(DebtorRange_Changed);
            SluDebtorTo.EditValueChanged += new EventHandler(DebtorRange_Changed);
        }

        private void BindDebtor(SearchLookUpEdit edit, GridView view, DataTable src)
        {
            edit.Properties.DataSource = src;
            edit.Properties.ValueMember = "DebtorCode";
            edit.Properties.DisplayMember = "DebtorCode";
            edit.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
            view.OptionsBehavior.AutoPopulateColumns = false;
            view.Columns.Clear();
            GridColumn c1 = view.Columns.AddVisible("DebtorCode");
            c1.Caption = "Code"; c1.Width = 90;
            GridColumn c2 = view.Columns.AddVisible("CompanyName");
            c2.Caption = "Customer"; c2.Width = 260;
            view.OptionsView.ShowAutoFilterRow = true;
            view.OptionsView.ShowIndicator = false;
        }

        private void BindContract()
        {
            if (_contracts == null) return;
            DataView dv = new DataView(_contracts);
            string f = "";
            string from = Val(SluDebtorFrom), to = Val(SluDebtorTo);
            if (from.Length > 0) f = "DebtorCode >= '" + from.Replace("'", "''") + "'";
            if (to.Length > 0) f += (f.Length > 0 ? " AND " : "") + "DebtorCode <= '" + to.Replace("'", "''") + "'";
            dv.RowFilter = f;
            SluContract.Properties.DataSource = dv;
            SluContract.Properties.ValueMember = "ContractNo";
            SluContract.Properties.DisplayMember = "ContractNo";
            SluContract.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
            SluContractView.OptionsBehavior.AutoPopulateColumns = false;
            SluContractView.Columns.Clear();
            GridColumn c1 = SluContractView.Columns.AddVisible("ContractNo");
            c1.Caption = "Contract No"; c1.Width = 120;
            GridColumn c2 = SluContractView.Columns.AddVisible("DebtorCode");
            c2.Caption = "Code"; c2.Width = 80;
            GridColumn c3 = SluContractView.Columns.AddVisible("CompanyName");
            c3.Caption = "Customer"; c3.Width = 240;
            GridColumn c4 = SluContractView.Columns.AddVisible("Description");
            c4.Caption = "Description"; c4.Width = 200;
            SluContractView.OptionsView.ShowAutoFilterRow = true;
            SluContractView.OptionsView.ShowIndicator = false;
        }

        private void DebtorRange_Changed(object sender, EventArgs e)
        {
            // "To" follows "From" when it is still empty, so picking one customer needs one click
            if (sender == SluDebtorFrom && Val(SluDebtorTo).Length == 0 && Val(SluDebtorFrom).Length > 0)
                SluDebtorTo.EditValue = SluDebtorFrom.EditValue;
            BindContract();
        }

        private static string Val(BaseEdit edit)
        {
            return edit.EditValue == null || edit.EditValue == DBNull.Value ? "" : edit.EditValue.ToString().Trim();
        }

        private static string Q(string s) { return "'" + s.Replace("'", "''") + "'"; }

        // ───────────────────── inquiry ─────────────────────

        private void BtnInquiry_Click(object sender, EventArgs e) { RunInquiry(); }

        private void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { RunInquiry(); e.Handled = true; }
        }

        private void Form_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5) { RunInquiry(); e.Handled = true; }
            else if (e.KeyCode == Keys.F6) { OpenTransactions(); e.Handled = true; }
            else if (e.KeyCode == Keys.F9) { BtnExport_Click(this, EventArgs.Empty); e.Handled = true; }
        }

        private void RunInquiry()
        {
            if (_dbSetting == null) return;
            string where = "1 = 1";
            string from = Val(SluDebtorFrom), to = Val(SluDebtorTo), contract = Val(SluContract), find = TxtSearch.Text.Trim();
            if (from.Length > 0) where += " AND c.DebtorCode >= " + Q(from);
            if (to.Length > 0) where += " AND c.DebtorCode <= " + Q(to);
            if (contract.Length > 0) where += " AND c.ContractNo = " + Q(contract);
            if (find.Length > 0)
            {
                string like = Q("%" + find.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%");
                where += " AND (i.ServiceItemNo LIKE " + like + " OR i.SerialNumber LIKE " + like + " OR i.ItemCode LIKE " + like +
                         " OR i.Description LIKE " + like + " OR c.ContractNo LIKE " + like + " OR i.ReferenceNo LIKE " + like + ")";
            }
            string status = CmbStatus.Text;
            if (status == "Active") where += " AND " + ACTIVE;
            else if (status == "Inactive") where += " AND NOT (" + ACTIVE + ")";
            string expiry = CmbExpiry.Text;
            if (expiry == "Expired") where += " AND " + EXPIRY + " < " + TODAY;
            else if (expiry == "Expired but still Active") where += " AND " + EXPIRY + " < " + TODAY + " AND " + ACTIVE;
            else if (expiry == "Expiring within 1 month") where += " AND " + EXPIRY + " >= " + TODAY + " AND " + EXPIRY + " <= DATEADD(month, 1, " + TODAY + ")";
            else if (expiry == "Not expired") where += " AND " + EXPIRY + " >= " + TODAY;
            else if (expiry == "No expiry date") where += " AND " + EXPIRY + " IS NULL";
            if (DtExpiryFrom.EditValue is DateTime)
                where += " AND " + EXPIRY + " >= '" + ((DateTime)DtExpiryFrom.EditValue).ToString("yyyy-MM-dd") + "'";
            if (DtExpiryTo.EditValue is DateTime)
                where += " AND " + EXPIRY + " <= '" + ((DateTime)DtExpiryTo.EditValue).ToString("yyyy-MM-dd") + "'";

            try
            {
                Cursor = Cursors.WaitCursor;
                _machines = _dbSetting.GetDataTable(MachineSql(where), false);
                GridMachine.DataSource = _machines;
                ConfigureMachineGrid();
                UpdateLegend();
                ShowDetail();
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Inquiry failed:\r\n" + ex.Message, "Contract Card Inquiry", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }

        // Status = the Active / Inactive tick of the machine and its contract (what the contract screen shows);
        // Expiry = the machine's own expiry date, else the contract's. The two are separate on purpose:
        // a machine can be past its expiry date and still be ticked Active (user 11/12/2026 - those are coloured red).
        private const string ACTIVE = "ISNULL(i.Inactive,'N') <> 'Y' AND ISNULL(c.Inactive,'N') <> 'Y'";
        private const string EXPIRY = "ISNULL(i.ServiceExpiryDate, c.ServiceExpiryDate)";
        private const string TODAY = "CAST(GETDATE() AS date)";

        private static string MachineSql(string where)
        {
            // The DO = the latest (not cancelled) delivery order of this serial number (this customer first, else the latest to anyone - see DO Debtor),
            // through AutoCount's own serial-number records (SerialNoTrans).
            // Column order = grid order: the expiry columns sit right after the serial so they are on screen without scrolling.
            return
                "SELECT c.ContractKey, i.ItemKey, c.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, c.ContractNo, i.ServiceItemNo, " +
                "  ISNULL(i.ItemCode,'') AS MachineModel, ISNULL(i.SerialNumber,'') AS SerialNo, " +
                "  " + EXPIRY + " AS ExpiryDate, DATEDIFF(day, " + TODAY + ", " + EXPIRY + ") AS DaysLeft, " +
                "  CASE WHEN " + ACTIVE + " THEN 'Active' ELSE 'Inactive' END AS Status, " +
                "  CASE WHEN " + EXPIRY + " IS NULL THEN 'No expiry date' " +
                "       WHEN " + EXPIRY + " < " + TODAY + " THEN 'Expired' " +
                "       WHEN " + EXPIRY + " <= DATEADD(month, 1, " + TODAY + ") THEN 'Expiring within 1 month' " +
                "       ELSE 'Not expired' END AS ExpiryStatus, " +
                "  dox.DocNo AS DONo, dox.DocDate AS DODate, dox.DebtorCode AS DODebtor, " +
                "  ISNULL(NULLIF(i.ContractTypeCode,''), c.ContractTypeCode) AS ContractType, " +
                "  ISNULL(it.Description,'') AS ModelDescription, ISNULL(i.Description,'') AS Location, " +
                "  ISNULL(NULLIF(i.ReferenceNo,''), c.ReferenceNo) AS RefNo, " +
                "  c.ContractDate, ISNULL(i.ServiceStartDate, c.ServiceStartDate) AS StartDate, " +
                "  c.ServiceExpiryDate AS ContractExpiry, " +
                "  ISNULL(i.InactiveDate, c.InactiveDate) AS InactiveDate, " +
                "  (SELECT COUNT(*) FROM dbo.zSCP2_ItemMeter m WHERE m.ItemKey = i.ItemKey) AS Meters, " +
                "  ISNULL(NULLIF(i.DelBranchCode,''), c.DelBranchCode) AS Branch, ISNULL(i.StaffCode, c.StaffCode) AS Agent " +
                "FROM dbo.zSCP2_Item i JOIN dbo.zSCP2_Contract c ON c.ContractKey = i.ContractKey " +
                "LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode " +
                "LEFT JOIN dbo.Item it ON it.ItemCode = i.ItemCode " +
                "OUTER APPLY (SELECT TOP 1 h.DocNo, h.DocDate, h.DebtorCode FROM dbo.SerialNoTrans s JOIN dbo.DO h ON h.DocKey = s.DocKey " +
                "             WHERE s.DocType = 'DO' AND ISNULL(i.SerialNumber,'') <> '' AND s.FromSerialNo = i.SerialNumber " +
                "               AND ISNULL(h.Cancelled,'F') <> 'T' " +
                "             ORDER BY CASE WHEN h.DebtorCode = c.DebtorCode THEN 0 ELSE 1 END, h.DocDate DESC, h.DocKey DESC) dox " +
                "WHERE " + where + " ORDER BY c.DebtorCode, c.ContractNo, i.Pos, i.ServiceItemNo";
        }

        private bool _configured;

        private void ConfigureMachineGrid()
        {
            if (_configured) return;
            _configured = true;
            GridViewMachine.PopulateColumns();
            Col(GridViewMachine, "ContractKey", null, 0, false);
            Col(GridViewMachine, "ItemKey", null, 0, false);
            Col(GridViewMachine, "DebtorCode", "Debtor Code", 90, true);
            Col(GridViewMachine, "DebtorName", "Debtor Name", 200, true);
            Col(GridViewMachine, "ContractNo", "Contract No", 110, true);
            Col(GridViewMachine, "ServiceItemNo", "Service Item No", 110, true);
            Col(GridViewMachine, "MachineModel", "Machine Model", 120, true);
            Col(GridViewMachine, "SerialNo", "Serial No", 100, true);
            Col(GridViewMachine, "ExpiryDate", "Expiry Date", 85, true);
            Col(GridViewMachine, "DaysLeft", "Days Left", 65, true);   // negative = days since it expired
            Col(GridViewMachine, "Status", "Status", 70, true);
            Col(GridViewMachine, "ExpiryStatus", "Expiry Status", 150, true);
            Col(GridViewMachine, "DONo", "DO No", 100, true);
            Col(GridViewMachine, "DODate", "DO Date", 80, true);
            Col(GridViewMachine, "DODebtor", "DO Debtor", 90, true);   // differs from Debtor Code when the machine was delivered under another account
            Col(GridViewMachine, "ContractType", "Contract Type", 90, true);
            Col(GridViewMachine, "ModelDescription", "Model Description", 180, true);
            Col(GridViewMachine, "Location", "Location / Description", 200, true);
            Col(GridViewMachine, "RefNo", "Ref No", 110, true);
            Col(GridViewMachine, "ContractDate", "Contract Date", 85, true);
            Col(GridViewMachine, "StartDate", "Service Start", 85, true);
            Col(GridViewMachine, "ContractExpiry", "Contract Expiry", 90, true);   // differs from Expiry Date when the machine has its own expiry date
            Col(GridViewMachine, "InactiveDate", "Inactive Date", 85, true);
            Col(GridViewMachine, "Meters", "Meters", 55, true);
            Col(GridViewMachine, "Branch", "Branch", 100, true);
            Col(GridViewMachine, "Agent", "Agent", 80, true);
            GridColumn first = GridViewMachine.Columns["ServiceItemNo"];
            if (first != null)
            {
                first.Summary.Clear();
                first.Summary.Add(DevExpress.Data.SummaryItemType.Count, "ServiceItemNo", "{0} machines");
            }
            DateFormat(GridViewMachine, "DODate", "ContractDate", "StartDate", "ExpiryDate", "ContractExpiry", "InactiveDate");

            // Row colours (user 11/12/2026). Grid format rules, not a RowStyle event, so the colours also go into the Excel export.
            // The four expressions never overlap, so a row gets at most one colour.
            AddRowRule("ExpiredActive", "[ExpiryStatus] = 'Expired' And [Status] = 'Active'", COLOR_EXPIRED_ACTIVE_BACK, COLOR_EXPIRED_ACTIVE_FORE);
            AddRowRule("Expiring", "[ExpiryStatus] = 'Expiring within 1 month' And [Status] = 'Active'", COLOR_EXPIRING_BACK, COLOR_EXPIRING_FORE);
            AddRowRule("NoExpiry", "[ExpiryStatus] = 'No expiry date' And [Status] = 'Active'", COLOR_NOEXPIRY_BACK, COLOR_NOEXPIRY_FORE);
            AddRowRule("ExpiredInactive", "[ExpiryStatus] = 'Expired' And [Status] = 'Inactive'", COLOR_EXPIRED_INACTIVE_BACK, COLOR_EXPIRED_INACTIVE_FORE);
        }

        // ───────────────────── expiry colours ─────────────────────

        private static readonly System.Drawing.Color COLOR_EXPIRED_ACTIVE_BACK = System.Drawing.Color.FromArgb(255, 199, 206);
        private static readonly System.Drawing.Color COLOR_EXPIRED_ACTIVE_FORE = System.Drawing.Color.FromArgb(156, 0, 6);
        private static readonly System.Drawing.Color COLOR_EXPIRING_BACK = System.Drawing.Color.FromArgb(255, 235, 156);
        private static readonly System.Drawing.Color COLOR_EXPIRING_FORE = System.Drawing.Color.FromArgb(156, 87, 0);
        private static readonly System.Drawing.Color COLOR_NOEXPIRY_BACK = System.Drawing.Color.FromArgb(221, 235, 247);
        private static readonly System.Drawing.Color COLOR_NOEXPIRY_FORE = System.Drawing.Color.FromArgb(31, 78, 121);
        private static readonly System.Drawing.Color COLOR_EXPIRED_INACTIVE_BACK = System.Drawing.Color.FromArgb(231, 230, 230);
        private static readonly System.Drawing.Color COLOR_EXPIRED_INACTIVE_FORE = System.Drawing.Color.FromArgb(100, 100, 100);

        private void AddRowRule(string name, string expression, System.Drawing.Color back, System.Drawing.Color fore)
        {
            DevExpress.XtraGrid.GridFormatRule rule = new DevExpress.XtraGrid.GridFormatRule();
            rule.Name = name;
            rule.Column = GridViewMachine.Columns["Status"];
            rule.ApplyToRow = true;
            DevExpress.XtraEditors.FormatConditionRuleExpression cond = new DevExpress.XtraEditors.FormatConditionRuleExpression();
            cond.Expression = expression;
            cond.Appearance.BackColor = back;
            cond.Appearance.ForeColor = fore;
            cond.Appearance.Options.UseBackColor = true;
            cond.Appearance.Options.UseForeColor = true;
            rule.Rule = cond;
            rule.Enabled = ChkHighlight.Checked;
            GridViewMachine.FormatRules.Add(rule);
        }

        private void ChkHighlight_CheckedChanged(object sender, EventArgs e)
        {
            foreach (DevExpress.XtraGrid.GridFormatRule rule in GridViewMachine.FormatRules)
                rule.Enabled = ChkHighlight.Checked;
            GridViewMachine.LayoutChanged();
            UpdateLegend();
        }

        private static string Hex(System.Drawing.Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        private static string Chip(string text, System.Drawing.Color back, System.Drawing.Color fore)
        {
            return "<backcolor=" + Hex(back) + "><color=" + Hex(fore) + ">  " + text + "  </color></backcolor>";
        }

        /// <summary>The colour legend, with how many rows of the current result have each colour.</summary>
        private void UpdateLegend()
        {
            int expiredActive = 0, expiring = 0, noExpiry = 0, expiredInactive = 0;
            bool counted = _machines != null;
            if (counted)
            {
                foreach (DataRow r in _machines.Rows)
                {
                    string st = r["Status"].ToString(), ex = r["ExpiryStatus"].ToString();
                    if (st == "Active" && ex == "Expired") expiredActive++;
                    else if (st == "Active" && ex == "Expiring within 1 month") expiring++;
                    else if (st == "Active" && ex == "No expiry date") noExpiry++;
                    else if (st == "Inactive" && ex == "Expired") expiredInactive++;
                }
            }
            string n1 = counted ? ": " + expiredActive.ToString("#,0") : "";
            string n2 = counted ? ": " + expiring.ToString("#,0") : "";
            string n3 = counted ? ": " + noExpiry.ToString("#,0") : "";
            string n4 = counted ? ": " + expiredInactive.ToString("#,0") : "";
            string head = ChkHighlight.Checked ? "<b>Colour legend</b>" : "<b>Colour legend</b> (switched off - tick Highlight to show the colours)";
            LblLegend.Text = head + "<br>" +
                Chip("Expired but still Active" + n1, COLOR_EXPIRED_ACTIVE_BACK, COLOR_EXPIRED_ACTIVE_FORE) + "   " +
                Chip("Expiring within 1 month" + n2, COLOR_EXPIRING_BACK, COLOR_EXPIRING_FORE) + "   " +
                Chip("Active, no expiry date" + n3, COLOR_NOEXPIRY_BACK, COLOR_NOEXPIRY_FORE) + "   " +
                Chip("Expired and Inactive" + n4, COLOR_EXPIRED_INACTIVE_BACK, COLOR_EXPIRED_INACTIVE_FORE) + "<br>" +
                "<color=#6E6E6E>Status = the Active / Inactive tick of the machine and its contract. Expiry = the machine's expiry date (the contract's when the machine has none).</color>";
        }

        private static void Col(GridView view, string field, string caption, int width, bool visible)
        {
            GridColumn c = view.Columns[field];
            if (c == null) return;
            c.Visible = visible;
            if (!visible) return;
            if (caption != null) c.Caption = caption;
            if (width > 0) c.Width = width;
        }

        private static void DateFormat(GridView view, params string[] fields)
        {
            foreach (string f in fields)
            {
                GridColumn c = view.Columns[f];
                if (c == null) continue;
                c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                c.DisplayFormat.FormatString = "dd/MM/yyyy";
            }
        }

        // ───────────────────── related data of the selected machine ─────────────────────

        private void GridViewMachine_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            ShowDetail();
        }

        private DataRow Current()
        {
            return GridViewMachine.FocusedRowHandle >= 0 ? GridViewMachine.GetDataRow(GridViewMachine.FocusedRowHandle) : null;
        }

        private void ShowDetail()
        {
            DataRow r = Current();
            if (r == null || _dbSetting == null)
            {
                GridMeters.DataSource = null; GridHistory.DataSource = null; GridSerial.DataSource = null; GridBilling.DataSource = null;
                return;
            }
            string key = Convert.ToInt64(r["ItemKey"]).ToString();
            string serial = r["SerialNo"].ToString();
            try
            {
                Bind(GridMeters, GridViewMeters, "Meters",
                    "SELECT MeterTypeCode AS [Meter Type], MeterRole AS [Role], Description, MachineSerialNo AS [Meter Serial], " +
                    "  MinimumCharges AS [Min Charges], ChargesRate AS [Rate], FOCQty AS [FOC Qty], RebateQtyInPercent AS [Rebate %], " +
                    "  InitialReading AS [Initial Reading], MeterMultiPriceCode AS [Multi Price], RentalStartDate AS [Rental Start], " +
                    "  RentalMonths AS [Rental Months], RentalBasis AS [Rental Basis] " +
                    "FROM dbo.zSCP2_ItemMeter WHERE ItemKey = " + key + " ORDER BY ItemMeterKey", "Rental Start");
                Bind(GridHistory, GridViewHistory, "History",
                    "SELECT h.DebtorCode AS [Debtor Code], ISNULL(d.CompanyName,'') AS [Debtor Name], h.ContractNo AS [Contract No], " +
                    "  h.GradeCode AS [Grade], h.StartDate AS [Start Date], h.EndDate AS [End Date], h.Remark " +
                    "FROM dbo.zSCP2_ItemDebtorHistory h LEFT JOIN dbo.Debtor d ON d.AccNo = h.DebtorCode " +
                    "WHERE h.ItemKey = " + key + " ORDER BY h.StartDate, h.HistoryKey", "Start Date", "End Date");
                // One query shape for every machine (a machine without a serial gets it empty), so the grid's
                // columns - and a saved layout - stay the same from machine to machine.
                Bind(GridSerial, GridViewSerial, "Serial",
                    "SELECT s.DocDate AS [Date], s.DocType AS [Doc Type], " +
                    "  COALESCE(a.DocNo, b.DocNo, g.DocNo, p.DocNo, pr.DocNo, cn.DocNo, rc.DocNo, si.DocNo, sa.DocNo, st.DocNo) AS [Doc No], " +
                    "  COALESCE(a.DebtorCode, b.DebtorCode, cn.DebtorCode, g.CreditorCode, p.CreditorCode, pr.CreditorCode, '') AS [Debtor / Creditor], " +
                    "  s.ItemCode AS [Item Code], s.Count AS [Qty], s.Remarks, s.Cancelled " +
                    "FROM dbo.SerialNoTrans s " +
                    "LEFT JOIN dbo.DO a ON s.DocType = 'DO' AND a.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.IV b ON s.DocType = 'IV' AND b.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.GR g ON s.DocType = 'GR' AND g.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.PI p ON s.DocType = 'PI' AND p.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.PR pr ON s.DocType = 'PR' AND pr.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.CN cn ON s.DocType = 'CN' AND cn.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.RCV rc ON s.DocType = 'SR' AND rc.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.ISS si ON s.DocType = 'SI' AND si.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.ADJ sa ON s.DocType = 'SA' AND sa.DocKey = s.DocKey " +
                    "LEFT JOIN dbo.XFER st ON s.DocType = 'ST' AND st.DocKey = s.DocKey " +
                    "WHERE s.FromSerialNo = " + Q(serial) + (serial.Length == 0 ? " AND 1 = 0" : "") + " ORDER BY s.DocDate, s.TransKey", "Date");
                Bind(GridBilling, GridViewBilling, "Billing",
                    "SELECT l.PeriodYear AS [Year], l.PeriodMonth AS [Month], m.MeterTypeCode AS [Meter Type], l.ReadingDate AS [Reading Date], " +
                    "  l.LastReading AS [Last Reading], l.Reading AS [Reading], l.Usage, l.FOCQty AS [FOC], l.BilledQty AS [Billed Qty], " +
                    "  l.UnitPrice AS [Rate], l.MinCharges AS [Min Charges], l.Charge, l.DocNo AS [Invoice No], l.Source " +
                    "FROM dbo.zSCP2_MeterReadingLog l JOIN dbo.zSCP2_ItemMeter m ON m.ItemMeterKey = l.ItemMeterKey " +
                    "WHERE m.ItemKey = " + key + " ORDER BY l.PeriodYear DESC, l.PeriodMonth DESC, m.MeterTypeCode", "Reading Date");
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Could not load the related data:\r\n" + ex.Message, "Contract Card Inquiry", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Bind(DevExpress.XtraGrid.GridControl grid, GridView view, string tab, string sql, params string[] dateFields)
        {
            DataTable t = _dbSetting.GetDataTable(sql, false);
            bool first = view.Columns.Count == 0;
            grid.DataSource = t;
            if (!first) return;   // same query shape every time: keep the columns (and the user's layout) as they are
            view.PopulateColumns();
            view.BestFitColumns();
            DateFormat(view, dateFields);
            AutoCount.XtraUtils.CustomizeGridLayout gl = NewLayout(LAYOUT_KEY + "." + tab, view);
            if (gl != null) _layoutDetail[view] = gl;
        }

        // ───────────────────── actions ─────────────────────

        private void GridViewMachine_DoubleClick(object sender, EventArgs e)
        {
            DevExpress.XtraGrid.Views.Grid.ViewInfo.GridHitInfo hit =
                GridViewMachine.CalcHitInfo(GridMachine.PointToClient(Control.MousePosition));
            if (!hit.InRow) return;
            if (CmbDoubleClick.SelectedIndex == 1) OpenContract();
            else OpenTransactions();
        }

        // ───────────────────── what a double-click opens (user 14/12/2026) ─────────────────────
        // Default = the machine's Transactions; the page's "Double-click a row opens:" box can switch it to the
        // Contract. Remembered per AutoCount user on this PC in %LOCALAPPDATA%\ATP\ContractCardInquiry.txt
        // (lines "DoubleClick.<user>=Transactions|Contract"); nothing is written to the book.

        private const string DBLCLICK_TRANSACTIONS = "Transactions";
        private const string DBLCLICK_CONTRACT = "Contract";
        private bool _loadingChoice;

        private static string ChoiceFile()
        {
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ATP", "ContractCardInquiry.txt");
        }

        private static string ChoiceKey()
        {
            string user = "";
            try { if (UserSession.CurrentUserSession != null) user = UserSession.CurrentUserSession.LoginUserID; } catch { }
            return "DoubleClick." + (string.IsNullOrEmpty(user) ? "*" : user.Trim().ToUpperInvariant()) + "=";
        }

        private void LoadDoubleClickChoice()
        {
            _loadingChoice = true;
            try
            {
                int index = 0;
                string file = ChoiceFile();
                if (System.IO.File.Exists(file))
                {
                    string key = ChoiceKey();
                    foreach (string line in System.IO.File.ReadAllLines(file))
                        if (line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                            index = line.Substring(key.Length).Trim() == DBLCLICK_CONTRACT ? 1 : 0;
                }
                CmbDoubleClick.SelectedIndex = index;
            }
            catch { CmbDoubleClick.SelectedIndex = 0; }   // a preference must never stop the screen
            finally { _loadingChoice = false; }
        }

        private void CmbDoubleClick_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loadingChoice) return;
            try
            {
                string file = ChoiceFile();
                string key = ChoiceKey();
                System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
                if (System.IO.File.Exists(file))
                    foreach (string line in System.IO.File.ReadAllLines(file))
                        if (!line.StartsWith(key, StringComparison.OrdinalIgnoreCase)) lines.Add(line);
                lines.Add(key + (CmbDoubleClick.SelectedIndex == 1 ? DBLCLICK_CONTRACT : DBLCLICK_TRANSACTIONS));
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
                System.IO.File.WriteAllLines(file, lines.ToArray());
            }
            catch { }   // not remembered this time - the choice still works until the screen closes
        }

        private void BtnOpenContract_Click(object sender, EventArgs e) { OpenContract(); }

        private void BtnTransactions_Click(object sender, EventArgs e) { OpenTransactions(); }

        /// <summary>User 14/12/2026: pick a machine, see its invoices (no + date + time), meter usage and rental; double-click opens the invoice.</summary>
        private void OpenTransactions()
        {
            DataRow r = Current();
            if (r == null)
            {
                XtraMessageBox.Show("Select a machine row first.", "Transactions");
                return;
            }
            using (MachineTransactions_Form f = new MachineTransactions_Form(_dbSetting, Convert.ToInt64(r["ItemKey"])))
            {
                f.ShowDialog(this);
            }
        }

        private void OpenContract()
        {
            DataRow r = Current();
            if (r == null) return;
            zSCP2_Contract_Form f = new zSCP2_Contract_Form(_dbSetting, Convert.ToInt64(r["ContractKey"]));
            f.Show(this);
        }

        private void BtnExport_Click(object sender, EventArgs e)
        {
            if (_machines == null || _machines.Rows.Count == 0) return;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "Excel Workbook (*.xlsx)|*.xlsx";
                sfd.FileName = "Contract Card " + DateTime.Today.ToString("yyyyMMdd") + ".xlsx";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    GridViewMachine.ExportToXlsx(sfd.FileName);
                    XtraMessageBox.Show("Exported to:\r\n" + sfd.FileName, "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    XtraMessageBox.Show("Export failed:\r\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
