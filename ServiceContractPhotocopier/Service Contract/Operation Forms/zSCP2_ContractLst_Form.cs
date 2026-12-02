using System;
using System.Data;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// List form for the combined Service Contract module v2 (zSCP2_*). Single entry point that
    /// replaces the old separate "Maintain Service Contract" + "Maintain Service Item" menus.
    /// </summary>
    // SingleInstanceThreadForm(..., mergeMainMenu: true) merges AutoCount's main menu bar (File,
    // G/L, A/R, ... Service & Contract) into this window - the native "navbar" look.
    [AutoCount.PlugIn.MenuItem("Maintain Service Contract", MenuOrder = 200, ShowAsDialog = false)]
    [AutoCount.Application.SingleInstanceThreadForm(FormWindowState.Maximized, true)]
    public partial class zSCP2_ContractLst_Form : XtraForm
    {
        protected DBSetting _dbSetting;   // protected: shared with the "Maintain Service Item" alias subclass

        public zSCP2_ContractLst_Form() { InitializeComponent(); ApplyAutoCountToolbarImages(); }

        // Native AutoCount toolbar look: the official large icons (same ones Stock Item / Address
        // Maintenance use), image left + caption right, default boxed button style.
        private void ApplyAutoCountToolbarImages()
        {
            try
            {
                // GetAutoCountImage expects DPI-based dimensions (96/120/144...). Native AutoCount
                // forms use AutoScaleMode=Dpi so their AutoScaleDimensions ARE the DPI; ours is
                // Font-based (7,14) which would shrink the icons to ~1% — pass the real DPI instead.
                float dpi = 96f;
                try { dpi = this.DeviceDpi; } catch { }
                AutoCount.Images.IAutoCountImage img =
                    AutoCount.Images.ImageHelper.GetAutoCountImage(new System.Drawing.SizeF(dpi, dpi));
                this.BtnNew.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_New");
                this.BtnEdit.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_Edit");
                this.BtnDelete.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_Delete2");
                this.BtnRefresh.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_Refresh");
                this.BtnFind.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_Find");
                this.BtnExit.ImageOptions.Image = ServiceContractPhotocopier.Classes.ScpImage.Get(img, "GetLargeImage_Close");
            }
            catch { }   // icons are cosmetic — never block the form over an image lookup
        }

        public zSCP2_ContractLst_Form(UserSession userSession) : this()
        {
            if (userSession != null) _dbSetting = userSession.DBSetting;
            this.Load += new EventHandler(OnFormLoad);
        }

        public zSCP2_ContractLst_Form(DBSetting dbSetting) : this()
        {
            _dbSetting = dbSetting;
            this.Load += new EventHandler(OnFormLoad);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            if (_dbSetting == null) return;
            LoadGrid();
            GridView.DoubleClick += new EventHandler(GridView_DoubleClick);
        }

        // Virtual so the "Maintain Service Item" alias can present the SAME data at service-item
        // level (one row per CSSI) while every CRUD handler below keeps working off row["ContractKey"].
        protected virtual void LoadGrid()
        {
            try
            {
                DataTable dt = _dbSetting.GetDataTable(
                    "SELECT ContractKey, ContractNo, ContractTypeCode, DebtorCode, DebtorName, ContractDate, " +
                    "ServiceStartDate, ServiceExpiryDate, ContractValue, BillingDay, BillOnMonthEnd, BillingMode, " +
                    "Agent, Area, DeptNo, ProjNo, ReferenceNo, Description, ItemCount, Inactive, " +
                    "CreatedBy, CreatedDate, ModifiedBy, LastModifiedDate " +
                    "FROM [dbo].[zvSCP2_ContractList] ORDER BY ContractNo", false);
                bool withDO = FillDOColumn(dt);
                Grid.DataSource = dt;
                EnsureContractDateColumns();
                EnsureAuditColumns();
                if (withDO) EnsureDOColumn();
            }
            catch (Exception ex) { XtraMessageBox.Show("Load failed:\r\n" + ex.Message, "Error"); }
        }

        // Contract Start / Contract Expiry columns with a traffic-light Expiry (red = expired,
        // amber = expiring within 30 days, green = active), plus a renewal-reminder count in the
        // green header. Runs after every load; column creation is once-only.
        private System.Drawing.Font _expiryBold;
        private void EnsureContractDateColumns()
        {
            if (GridView.Columns.ColumnByFieldName("ServiceStartDate") == null)
            {
                DevExpress.XtraGrid.Columns.GridColumn cs = GridView.Columns.AddVisible("ServiceStartDate");
                cs.Caption = "Contract Start";
                cs.Width = 95;
                DevExpress.XtraGrid.Columns.GridColumn cx =
                    GridView.Columns.ColumnByFieldName("ContractDate");
                cs.VisibleIndex = cx != null ? cx.VisibleIndex + 1 : 5;
            }
            if (GridView.Columns.ColumnByFieldName("ServiceExpiryDate") == null)
            {
                DevExpress.XtraGrid.Columns.GridColumn ce = GridView.Columns.AddVisible("ServiceExpiryDate");
                ce.Caption = "Contract Expiry";
                ce.Width = 100;
                DevExpress.XtraGrid.Columns.GridColumn cs2 =
                    GridView.Columns.ColumnByFieldName("ServiceStartDate");
                ce.VisibleIndex = cs2 != null ? cs2.VisibleIndex + 1 : 6;
            }
            GridView.RowCellStyle -= ContractList_ExpiryCellStyle;   // avoid double-subscribe on Refresh
            GridView.RowCellStyle += ContractList_ExpiryCellStyle;

            // Renewal reminder: how many ACTIVE contracts expire within the next 30 days.
            try
            {
                int soon = 0, noStart = 0;
                DataTable src = Grid.DataSource as DataTable;
                if (src != null && src.Columns.Contains("ServiceExpiryDate"))
                    foreach (DataRow r in src.Rows)
                    {
                        if (Convert.ToString(r["Inactive"]) == "Y") continue;
                        if (src.Columns.Contains("ServiceStartDate") && r["ServiceStartDate"] == DBNull.Value) noStart++;
                        if (r["ServiceExpiryDate"] == DBNull.Value) continue;
                        DateTime xp = Convert.ToDateTime(r["ServiceExpiryDate"]).Date;
                        if (xp >= DateTime.Today && xp <= DateTime.Today.AddDays(30)) soon++;
                    }
                string hint = soon > 0
                    ? "⚠  " + soon + " contract(s) expiring within 30 days — check the amber Contract Expiry dates below."
                    : "In this window, you can create, modify, or delete service contracts and their service items.";
                // #76 (29/9): a contract with no start is never checked for late or skipped months in the
                // Meter Invoice Run. The list is this grid: filter Contract Start on (Blanks).
                if (noStart > 0)
                    hint += "   ⚠  " + noStart + " without a Contract Start — the Meter Invoice Run cannot tell which of their months are late " +
                            "(filter Contract Start on (Blanks) to list them).";
                PanelHeaderTop.Hint = hint;
            }
            catch { }
        }

        /// <summary>Feedback ATP-13: each contract's delivery orders -- the DO its machines came from, or
        /// went out on -- read live from the machines' serial numbers on AutoCount's DOs to that
        /// customer. Added to the loaded table in memory, so the list view itself is unchanged.
        /// False when the DOs could not be read (the column is then left off, rather than claiming
        /// every contract has none).</summary>
        private bool FillDOColumn(DataTable dt)
        {
            System.Collections.Generic.Dictionary<long, string> dos;
            try { dos = ServiceContractPhotocopier.Classes.ScpContractDO.SummaryByContract(_dbSetting); }
            catch { return false; }
            if (!dt.Columns.Contains("DONo")) dt.Columns.Add("DONo", typeof(string));
            foreach (DataRow r in dt.Rows)
            {
                string s;
                long ck = r["ContractKey"] == DBNull.Value ? 0L : Convert.ToInt64(r["ContractKey"]);
                r["DONo"] = dos.TryGetValue(ck, out s) ? s : "";
            }
            return true;
        }

        private void EnsureDOColumn()
        {
            if (GridView.Columns.ColumnByFieldName("DONo") == null)
            {
                DevExpress.XtraGrid.Columns.GridColumn c = GridView.Columns.AddVisible("DONo");
                c.Caption = "DO";
                c.Width = 150;
                c.OptionsColumn.AllowEdit = false;
                c.ToolTip = "The delivery order(s) this contract's machines came from or went out on. " +
                    "Double-click to open it. No DO yet = open the contract and press Transfer Machine to DO.";
                DevExpress.XtraGrid.Columns.GridColumn refCol = GridView.Columns.ColumnByFieldName("ReferenceNo");
                if (refCol != null && refCol.Visible) c.VisibleIndex = refCol.VisibleIndex + 1;
                GridView.CustomColumnDisplayText +=
                    new DevExpress.XtraGrid.Views.Base.CustomColumnDisplayTextEventHandler(ContractList_DODisplayText);
                GridView.RowCellStyle +=
                    new DevExpress.XtraGrid.Views.Grid.RowCellStyleEventHandler(ContractList_DOCellStyle);
            }
        }

        /// <summary>
        /// Double-click opens the contract, as it always has -- except on the DO column, where the
        /// delivery order itself opens in AutoCount's own screen. The cell can list more than one,
        /// so more than one puts up the numbers and opens the one picked: opening "the first" would
        /// be a guess the user cannot see being made.
        /// </summary>
        private void GridView_DoubleClick(object sender, EventArgs e)
        {
            DevExpress.XtraGrid.Views.Grid.GridView v = sender as DevExpress.XtraGrid.Views.Grid.GridView;
            if (v == null) { OnEdit(null, null); return; }

            DevExpress.XtraGrid.Views.Grid.ViewInfo.GridHitInfo hit =
                v.CalcHitInfo(v.GridControl.PointToClient(System.Windows.Forms.Control.MousePosition));
            if (hit == null || !hit.InRowCell || hit.Column == null || hit.Column.FieldName != "DONo")
            {
                OnEdit(null, null);
                return;
            }
            if (hit.RowHandle < 0) return;

            string cell = Convert.ToString(v.GetRowCellValue(hit.RowHandle, "DONo")).Trim();
            if (cell.Length == 0)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this,
                    "None of this contract's machines is on a delivery order yet.\r\n\r\n" +
                    "Open the contract and press Transfer Machine to DO.",
                    "Open DO", System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Information);
                return;
            }

            string[] numbers = cell.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < numbers.Length; i++) numbers[i] = numbers[i].Trim();

            if (numbers.Length == 1) { OpenDeliveryOrder(numbers[0]); return; }

            DevExpress.Utils.Menu.DXPopupMenu menu = new DevExpress.Utils.Menu.DXPopupMenu();
            foreach (string no in numbers)
            {
                string pick = no;   // captured per item, not the loop variable
                menu.Items.Add(new DevExpress.Utils.Menu.DXMenuItem(pick,
                    delegate(object s2, EventArgs e2) { OpenDeliveryOrder(pick); }));
            }
            menu.ShowPopup(v.GridControl, System.Windows.Forms.Control.MousePosition);
        }

        private void OpenDeliveryOrder(string docNo)
        {
            try
            {
                if (!ServiceContractPhotocopier.Classes.ScpContractDO.Open(_dbSetting, this, docNo))
                    DevExpress.XtraEditors.XtraMessageBox.Show(this,
                        docNo + " is no longer in the account book - it may have been deleted.",
                        "Open DO", System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                DevExpress.XtraEditors.XtraMessageBox.Show(this,
                    "Could not open " + docNo + ":\r\n" + ex.GetBaseException().Message,
                    "Open DO", System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Warning);
            }
        }

        private void ContractList_DODisplayText(object sender, DevExpress.XtraGrid.Views.Base.CustomColumnDisplayTextEventArgs e)
        {
            if (e.Column == null || e.Column.FieldName != "DONo") return;
            if (e.Value == null || e.Value == DBNull.Value || Convert.ToString(e.Value).Trim().Length == 0)
                e.DisplayText = "No DO yet";
        }

        // No DO yet: the warning colour, so an undelivered contract stands out in the list.
        private void ContractList_DOCellStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowCellStyleEventArgs e)
        {
            if (e.Column == null || e.Column.FieldName != "DONo" || e.RowHandle < 0) return;
            object v = GridView.GetRowCellValue(e.RowHandle, "DONo");
            if (v == null || v == DBNull.Value || Convert.ToString(v).Trim().Length == 0)
            {
                e.Appearance.BackColor = System.Drawing.Color.FromArgb(255, 236, 179);
                e.Appearance.ForeColor = System.Drawing.Color.FromArgb(150, 80, 0);
                e.Appearance.Options.UseBackColor = true;
                e.Appearance.Options.UseForeColor = true;
            }
        }

        /// <summary>Who made the contract and who last changed it, with the dates. Created once, after
        /// the first load; the column chooser can take any of them away again.</summary>
        private void EnsureAuditColumns()
        {
            AuditColumn("CreatedBy", "Created By", 90, "");
            AuditColumn("CreatedDate", "Created", 110, "dd/MM/yyyy HH:mm");
            AuditColumn("ModifiedBy", "Modified By", 90, "");
            AuditColumn("LastModifiedDate", "Last Modified", 110, "dd/MM/yyyy HH:mm");
        }

        private void AuditColumn(string field, string caption, int width, string dateFormat)
        {
            if (GridView.Columns.ColumnByFieldName(field) != null) return;
            DevExpress.XtraGrid.Columns.GridColumn c = GridView.Columns.AddVisible(field);
            c.Caption = caption;
            c.Width = width;
            c.OptionsColumn.AllowEdit = false;
            if (dateFormat.Length > 0)
            {
                c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                c.DisplayFormat.FormatString = dateFormat;
            }
        }

        private void ContractList_ExpiryCellStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowCellStyleEventArgs e)
        {
            // No Contract Start: amber, so the ones to fill stand out (#76).
            if (e.Column != null && e.Column.FieldName == "ServiceStartDate")
            {
                object sv = GridView.GetRowCellValue(e.RowHandle, e.Column);
                if (sv == null || sv == DBNull.Value)
                {
                    e.Appearance.BackColor = System.Drawing.Color.FromArgb(255, 224, 178);
                    e.Appearance.BackColor2 = e.Appearance.BackColor;
                    e.Appearance.Options.UseBackColor = true;
                }
                return;
            }
            if (e.Column == null || e.Column.FieldName != "ServiceExpiryDate") return;
            object v = GridView.GetRowCellValue(e.RowHandle, e.Column);
            if (v == null || v == DBNull.Value) return;
            DateTime expiry = Convert.ToDateTime(v).Date;
            if (expiry < DateTime.Today) e.Appearance.ForeColor = System.Drawing.Color.Firebrick;
            else if (expiry <= DateTime.Today.AddDays(30)) e.Appearance.ForeColor = System.Drawing.Color.DarkOrange;
            else e.Appearance.ForeColor = System.Drawing.Color.ForestGreen;
            if (_expiryBold == null) _expiryBold = new System.Drawing.Font(e.Appearance.Font, System.Drawing.FontStyle.Bold);
            e.Appearance.Font = _expiryBold;
        }

        private DataRow GetSelectedRow()
        {
            int rh = GridView.FocusedRowHandle;
            return rh < 0 ? null : GridView.GetDataRow(rh);
        }

        // Contract editors open NON-MODAL (user request): the list, other contracts and the rest
        // of AutoCount stay usable while a contract is being edited. The list refreshes whenever
        // an editor closes; an already-open contract is ACTIVATED instead of opened twice (two
        // editors on the same contract would silently overwrite each other's save).
        private readonly System.Collections.Generic.Dictionary<long, zSCP2_Contract_Form> _openEditors =
            new System.Collections.Generic.Dictionary<long, zSCP2_Contract_Form>();

        // Virtual so the "Maintain Service Item" alias can open the Service Item editor instead.
        protected virtual void OnNew(object sender, EventArgs e)
        {
            zSCP2_Contract_Form f = new zSCP2_Contract_Form(_dbSetting);
            f.FormClosed += delegate { LoadGrid(); };
            f.Show(this);
        }

        // Virtual so the "Maintain Service Item" alias can open the Service Item editor instead of the
        // contract editor (the list is item-level; editing a row must edit THAT item).
        protected virtual void OnEdit(object sender, EventArgs e)
        {
            DataRow row = GetSelectedRow();
            if (row == null) return;
            OpenContractEditor(Convert.ToInt64(row["ContractKey"]));
        }

        /// <summary>Opens one contract's editor, or brings it forward when it is already open. The
        /// list's Edit and Find's Edit both come here, so a contract opens one way only.</summary>
        protected void OpenContractEditor(long key)
        {
            zSCP2_Contract_Form open;
            if (_openEditors.TryGetValue(key, out open) && !open.IsDisposed)
            {
                if (open.WindowState == System.Windows.Forms.FormWindowState.Minimized)
                    open.WindowState = System.Windows.Forms.FormWindowState.Normal;
                open.Activate();
                return;
            }
            zSCP2_Contract_Form f = new zSCP2_Contract_Form(_dbSetting, key);
            _openEditors[key] = f;
            f.FormClosed += delegate { _openEditors.Remove(key); LoadGrid(); };
            f.Show(this);
        }

        // Virtual for the same reason: on the item list, Delete must remove only the selected ITEM,
        // not its whole contract and every sibling item.
        protected virtual void OnDelete(object sender, EventArgs e)
        {
            DataRow row = GetSelectedRow();
            if (row == null) return;
            System.Collections.Generic.List<long> keys = new System.Collections.Generic.List<long>();
            System.Collections.Generic.List<string> nos = new System.Collections.Generic.List<string>();
            keys.Add(Convert.ToInt64(row["ContractKey"]));
            nos.Add(row["ContractNo"].ToString());
            DeleteContracts(keys, nos);
        }

        /// <summary>Asks, deletes the contracts, and says whether it did. The list's Delete and
        /// Find's Delete both come here, so a contract is deleted one way only.</summary>
        protected bool DeleteContracts(System.Collections.Generic.List<long> keys, System.Collections.Generic.List<string> nos)
        {
            if (keys == null || keys.Count == 0) return false;
            string question = keys.Count == 1
                ? "Delete contract '" + nos[0] + "' and all its machines / meter config?\r\n" +
                  "ALL meter reading history of its machines is permanently deleted too."
                : "Delete these " + keys.Count + " contracts and all their machines / meter config?\r\n" +
                  string.Join(", ", nos.ToArray()) + "\r\n" +
                  "ALL meter reading history of their machines is permanently deleted too.";
            if (XtraMessageBox.Show(question, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            try
            {
                // FK cascade removes zSCP2_Item -> zSCP2_ItemMeter automatically.
                foreach (long key in keys)
                    _dbSetting.ExecuteNonQuery("DELETE FROM [dbo].[zSCP2_Contract] WHERE ContractKey=" + key);
                LoadGrid();
                return true;
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Delete failed:\r\n" + ex.Message, "Error");
                LoadGrid();
                return false;
            }
        }

        /// <summary>Find Service Contract, beside the list. One window: a second Find brings it forward.</summary>
        private FindContract_Form _find;

        private void OnFind(object sender, EventArgs e)
        {
            if (_find != null && !_find.IsDisposed)
            {
                if (_find.WindowState == FormWindowState.Minimized) _find.WindowState = FormWindowState.Normal;
                _find.Activate();
                return;
            }
            _find = new FindContract_Form(_dbSetting, OpenContractEditor, DeleteContracts);
            _find.Show(this);
        }

        private void OnRefresh(object sender, EventArgs e) { LoadGrid(); }
        private void OnExit(object sender, EventArgs e) { this.Close(); }
    }
}
