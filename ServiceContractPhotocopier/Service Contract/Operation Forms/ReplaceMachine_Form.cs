using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Windows.Forms;
using AutoCount.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Columns;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// Replace Machine: the old machine (picked on the contract's machine grid) stays in the contract, inactive
    /// from the replace date; the new one -- a new CSSI, or an existing machine that has no contract -- goes right
    /// below it with the old one's terms and its own initial readings. Every rule and the save are in
    /// <see cref="ScpMachineReplace"/>; this form only fills in a <see cref="ReplaceRequest"/> and shows what comes back.
    /// </summary>
    public partial class ReplaceMachine_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly long _contractKey;
        private readonly long _oldItemKey;
        private ReplaceRequest _req;
        private DataTable _meters;
        private DataTable _existing;
        private DataTable _items;
        private bool _loading;
        private bool _dirty;
        private bool _savedOk;

        /// <summary>True once the machine was replaced -- the contract screen reloads itself.</summary>
        public bool Replaced;
        /// <summary>The machine that took the old one's place.</summary>
        public long NewItemKey;
        public string NewServiceItemNo = "";

        public ReplaceMachine_Form()
        {
            InitializeComponent();
        }

        public ReplaceMachine_Form(DBSetting db, long contractKey, long oldItemKey) : this()
        {
            _db = db;
            _contractKey = contractKey;
            _oldItemKey = oldItemKey;
            this.Load += new EventHandler(OnFormLoad);
            this.FormClosing += new FormClosingEventHandler(OnFormClosing);
            BtnCheck.Click += new EventHandler(BtnCheck_Click);
            BtnReplace.Click += new EventHandler(BtnReplace_Click);
            BtnClose.Click += new EventHandler(BtnClose_Click);
            RdoKind.SelectedIndexChanged += new EventHandler(RdoKind_SelectedIndexChanged);
            SluExisting.EditValueChanged += new EventHandler(SluExisting_EditValueChanged);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            _loading = true;
            try
            {
                _req = ScpMachineReplace.Load(_db, _contractKey, _oldItemKey);
                if (_req == null)
                {
                    XtraMessageBox.Show("That machine is not in this contract any more.", "Replace Machine");
                    _savedOk = true;
                    Close();
                    return;
                }
                LblContract.Text = "Contract " + _req.ContractNo + "  -  " + _req.DebtorCode + " " + _req.DebtorName +
                                   "   (rental " + (_req.RentalBasis == 'P' ? "billed in advance" : "billed with the month's copies") + ")";
                LblOld.Text = "Old machine: " + _req.OldServiceItemNo + "  S/N " + _req.OldSerial + "  " + _req.OldItemCode +
                              (_req.OldRefNo.Length > 0 ? "  Ref " + _req.OldRefNo : "") +
                              "   last invoiced: " + (_req.OldLastBilledPeriod > 0 ? ScpMachineReplace.MonthLabel(_req.OldLastBilledPeriod) + " " + _req.OldLastBilledDocNo : "never by the plug-in") +
                              (_req.ConsolKey > 0 ? "   in Rental Consolidation " + _req.ConsolName : "");
                Text = "Replace Machine - " + _req.OldServiceItemNo;
                DtReplace.EditValue = DateTime.Today;
                TxtRefNo.Text = _req.OldRefNo;
                TxtDesc.Text = _req.OldDescription;
                RdoKind.SelectedIndex = 0;
                BuildLookups();
                BuildMeterGrid();
                ApplyKind();
                bool right = ScpMachineReplace.CanReplaceRight();
                BtnReplace.Enabled = right;
                if (!right) LblBottomHint.Text = "You do not have the REPLACE MACHINE right: you can check, not replace.";
                MemoPreview.Text = "Enter the replace date and the new machine, then press Check & Preview.";
            }
            finally { _loading = false; }
            WireDirty();
        }

        private void BuildLookups()
        {
            try { _existing = ScpMachineReplace.ContractlessMachines(_db); }
            catch { _existing = new DataTable(); }
            SluExisting.Properties.DataSource = _existing;
            SluExisting.Properties.ValueMember = "ItemKey";
            SluExisting.Properties.DisplayMember = "ServiceItemNo";
            SluExistingView.OptionsBehavior.AutoPopulateColumns = false;
            SluExistingView.Columns.Clear();
            AddCol(SluExistingView, "ServiceItemNo", "CSSI", 110);
            AddCol(SluExistingView, "SerialNumber", "Serial", 100);
            AddCol(SluExistingView, "ItemCode", "Item Code", 110);
            AddCol(SluExistingView, "Description", "Description", 220);
            AddCol(SluExistingView, "OwnerDebtorCode", "Owner", 90);

            try { _items = zSCP2_Contract_Form.LoadMachineItemLookup(_db); }
            catch { _items = new DataTable(); }
            SluItemCode.Properties.DataSource = _items;
            SluItemCode.Properties.ValueMember = "ItemCode";
            SluItemCode.Properties.DisplayMember = "ItemCode";
            SluItemCodeView.OptionsBehavior.AutoPopulateColumns = false;
            SluItemCodeView.Columns.Clear();
            AddCol(SluItemCodeView, "ItemCode", "Item Code", 120);
            AddCol(SluItemCodeView, "Description", "Description", 260);
        }

        private static void AddCol(DevExpress.XtraGrid.Views.Grid.GridView v, string field, string caption, int width)
        {
            GridColumn c = v.Columns.AddVisible(field);
            c.Caption = caption;
            c.Width = width;
        }

        private void BuildMeterGrid()
        {
            _meters = new DataTable();
            _meters.Columns.Add("Key", typeof(long));
            _meters.Columns.Add("Meter", typeof(string));
            _meters.Columns.Add("Name", typeof(string));
            _meters.Columns.Add("Role", typeof(string));
            _meters.Columns.Add("Price", typeof(decimal));
            _meters.Columns.Add("Foc", typeof(decimal));
            _meters.Columns.Add("Rebate", typeof(decimal));
            _meters.Columns.Add("Ladder", typeof(string));
            _meters.Columns.Add("RentalStart", typeof(DateTime));
            _meters.Columns.Add("N", typeof(int));
            _meters.Columns.Add("OldReading", typeof(decimal));
            _meters.Columns.Add("OldDate", typeof(DateTime));
            _meters.Columns.Add("NewReading", typeof(decimal));
            _meters.Columns.Add("IsRead", typeof(bool));
            foreach (ReplaceMeterLine x in _req.Meters)
            {
                DataRow r = _meters.NewRow();
                r["Key"] = x.OldItemMeterKey;
                r["Meter"] = x.MeterTypeCode;
                r["Name"] = x.Description.Length > 0 ? x.Description : x.MeterTypeName;
                r["Role"] = x.MeterRole + (x.IsWaive ? " (waive)" : "");
                r["Price"] = x.IsFlat ? Math.Max(x.Rate, x.MinCharges) : x.Rate;
                r["Foc"] = x.Foc;
                r["Rebate"] = x.RebatePct;
                r["Ladder"] = x.Ladder + (x.HasCustomTiers ? (x.Ladder.Length > 0 ? " + " : "") + "own tiers" : "");
                if (x.IsRental && x.EffRentalStart.HasValue) r["RentalStart"] = x.EffRentalStart.Value;
                if (x.IsRental && x.EffRentalMonths > 0) r["N"] = x.EffRentalMonths;
                if (x.IsRead)
                {
                    r["OldReading"] = x.LastReading;
                    if (x.LastReadingDate.HasValue) r["OldDate"] = x.LastReadingDate.Value;
                    r["NewReading"] = 0m;
                }
                r["IsRead"] = x.IsRead;
                _meters.Rows.Add(r);
            }
            GridMeters.DataSource = _meters;
            GridViewMeters.ShowingEditor += new System.ComponentModel.CancelEventHandler(GridViewMeters_ShowingEditor);
            GridViewMeters.RowCellStyle += new DevExpress.XtraGrid.Views.Grid.RowCellStyleEventHandler(GridViewMeters_RowCellStyle);
        }

        // only a counter that is read takes an initial reading
        private void GridViewMeters_ShowingEditor(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (GridViewMeters.FocusedColumn != ColNewReading) { e.Cancel = true; return; }
            object v = GridViewMeters.GetRowCellValue(GridViewMeters.FocusedRowHandle, "IsRead");
            if (v == null || v == DBNull.Value || !Convert.ToBoolean(v)) e.Cancel = true;
        }

        private static readonly System.Drawing.Color _mustFill = System.Drawing.Color.FromArgb(255, 249, 196);

        private void GridViewMeters_RowCellStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowCellStyleEventArgs e)
        {
            if (e.Column != ColNewReading) return;
            object v = GridViewMeters.GetRowCellValue(e.RowHandle, "IsRead");
            if (v != null && v != DBNull.Value && Convert.ToBoolean(v)) e.Appearance.BackColor = _mustFill;
        }

        private bool ExistingKind { get { return RdoKind.SelectedIndex == 1; } }

        private void RdoKind_SelectedIndexChanged(object sender, EventArgs e) { ApplyKind(); }

        private bool _filledFromExisting;

        private void ApplyKind()
        {
            bool ex = ExistingKind;
            SluExisting.Enabled = ex;
            LblExisting.Enabled = ex;
            TxtNewNo.Enabled = !ex;
            TxtSerial.Enabled = !ex;
            SluItemCode.Enabled = !ex;
            TxtDesc.Enabled = !ex;
            if (ex) FillFromExisting();
            else if (_filledFromExisting)
            {
                // back to a new machine: the existing machine's facts are not the new one's
                TxtNewNo.Text = "";
                TxtSerial.Text = "";
                SluItemCode.EditValue = null;
                TxtDesc.Text = _req != null ? _req.OldDescription : "";
                _filledFromExisting = false;
            }
        }

        private void SluExisting_EditValueChanged(object sender, EventArgs e) { if (ExistingKind) FillFromExisting(); }

        /// <summary>An existing machine brings its own number, serial, model and description (shown, not edited).</summary>
        private void FillFromExisting()
        {
            long k = Key(SluExisting.EditValue);
            DataRow[] f = k > 0 && _existing != null ? _existing.Select("ItemKey = " + k) : new DataRow[0];
            if (f.Length == 0) return;
            TxtNewNo.Text = Convert.ToString(f[0]["ServiceItemNo"]);
            TxtSerial.Text = Convert.ToString(f[0]["SerialNumber"]);
            SluItemCode.EditValue = Convert.ToString(f[0]["ItemCode"]).Length > 0 ? (object)Convert.ToString(f[0]["ItemCode"]) : null;
            TxtDesc.Text = Convert.ToString(f[0]["Description"]);
            _filledFromExisting = true;
        }

        /// <summary>The screen into the request.</summary>
        private void Collect()
        {
            GridViewMeters.CloseEditor();
            GridViewMeters.UpdateCurrentRow();
            _req.ReplaceDate = DtReplace.EditValue == null || DtReplace.EditValue == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(DtReplace.EditValue).Date;
            if (ExistingKind)
            {
                _req.NewItemKey = Key(SluExisting.EditValue);
                _req.NewServiceItemNo = "";
                _req.NewSerial = TxtSerial.Text.Trim();
                _req.NewItemCode = "";
                _req.NewDescription = "";
            }
            else
            {
                _req.NewItemKey = 0;
                _req.NewServiceItemNo = TxtNewNo.Text.Trim();
                _req.NewSerial = TxtSerial.Text.Trim();
                _req.NewItemCode = SluItemCode.EditValue == null || SluItemCode.EditValue == DBNull.Value ? "" : Convert.ToString(SluItemCode.EditValue).Trim();
                _req.NewDescription = TxtDesc.Text.Trim();
            }
            _req.NewRefNo = TxtRefNo.Text.Trim();
            _req.Remark = (MemoRemark.Text ?? "").Trim();
            foreach (DataRow r in _meters.Rows)
            {
                long k = Convert.ToInt64(r["Key"]);
                foreach (ReplaceMeterLine x in _req.Meters)
                    if (x.OldItemMeterKey == k)
                        x.NewInitialReading = r["NewReading"] == DBNull.Value ? 0m : Convert.ToDecimal(r["NewReading"]);
            }
        }

        private void BtnCheck_Click(object sender, EventArgs e)
        {
            if (_req == null) return;
            Collect();
            if (ExistingKind && _req.NewItemKey <= 0) { MemoPreview.Text = "NOT POSSIBLE: pick the existing machine."; return; }
            ReplaceCheckResult ck = ScpMachineReplace.Check(_db, _req);
            MemoPreview.Text = ck.Text();
        }

        private void BtnReplace_Click(object sender, EventArgs e)
        {
            if (_req == null) return;
            Collect();
            if (ExistingKind && _req.NewItemKey <= 0) { XtraMessageBox.Show("Pick the existing machine.", "Replace Machine"); return; }
            ReplaceCheckResult ck = ScpMachineReplace.Check(_db, _req);
            MemoPreview.Text = ck.Text();
            if (!ck.Ok)
            {
                XtraMessageBox.Show("The machine cannot be replaced:\r\n\r\n" + string.Join("\r\n", ck.Errors.ToArray()), "Replace Machine",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string ask = string.Join("\r\n", ck.Plan.ToArray());
            if (ck.Warnings.Count > 0) ask += "\r\n\r\nPlease note:\r\n- " + string.Join("\r\n- ", ck.Warnings.ToArray());
            if (XtraMessageBox.Show(ask + "\r\n\r\nReplace " + _req.OldServiceItemNo + " now?", "Replace Machine",
                    MessageBoxButtons.YesNo, ck.Warnings.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes) return;
            ReplaceResult res;
            try
            {
                Cursor = Cursors.WaitCursor;
                res = ScpMachineReplace.Apply(_db, _req);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Nothing was changed:\r\n\r\n" + ex.Message, "Replace Machine", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally { Cursor = Cursors.Default; }
            Replaced = true;
            NewItemKey = res.NewItemKey;
            NewServiceItemNo = res.NewServiceItemNo;
            _savedOk = true;
            _dirty = false;
            XtraMessageBox.Show(string.Join("\r\n", res.Done.ToArray()), "Replace Machine - done", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void BtnClose_Click(object sender, EventArgs e) { Close(); }

        // ---- rule 8: unsaved changes ----
        private void WireDirty()
        {
            EventHandler d = delegate { if (!_loading) _dirty = true; };
            DtReplace.EditValueChanged += d;
            RdoKind.EditValueChanged += d;
            SluExisting.EditValueChanged += d;
            TxtNewNo.EditValueChanged += d;
            TxtSerial.EditValueChanged += d;
            SluItemCode.EditValueChanged += d;
            TxtDesc.EditValueChanged += d;
            TxtRefNo.EditValueChanged += d;
            MemoRemark.EditValueChanged += d;
            GridViewMeters.CellValueChanged += delegate { if (!_loading) _dirty = true; };
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_dirty || _savedOk) return;
            if (XtraMessageBox.Show("You have unsaved changes. Discard them and close?", "Replace Machine",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
        }

        private static long Key(object v)
        {
            long k;
            return v != null && v != DBNull.Value && long.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out k) ? k : 0L;
        }
    }
}
