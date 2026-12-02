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
    /// Renew the same contract: new rental terms per rental meter (type, price, N, start), the
    /// contract's new expiry, an optional new Ref No and a remark; the preview shows what the next
    /// invoice prints, worked out by the billing code; the renewal history lists the old terms.
    /// Every rule and the save are in <see cref="ScpContractRenewal"/> -- this form only fills in a
    /// <see cref="RenewalRequest"/> and shows what comes back. Opened read-only (history only) from
    /// the contract's "Renewal History", or when the user lacks the RENEW CONTRACT right.
    /// </summary>
    public partial class ContractRenew_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly long _contractKey;
        private bool _historyOnly;
        private RenewalRequest _req;
        private DataTable _lines;
        private bool _loading;
        private bool _dirty;
        private bool _savedOk;
        private bool _expiryTouched;

        /// <summary>True once a renewal was saved -- the contract screen reloads itself.</summary>
        public bool Renewed;

        public ContractRenew_Form()
        {
            InitializeComponent();
        }

        public ContractRenew_Form(DBSetting db, long contractKey, bool historyOnly) : this()
        {
            _db = db;
            _contractKey = contractKey;
            _historyOnly = historyOnly;
            this.Load += new EventHandler(OnFormLoad);
            this.FormClosing += new FormClosingEventHandler(OnFormClosing);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            if (_db == null) return;
            if (!_historyOnly && !ScpContractRenewal.CanRenewRight()) _historyOnly = true;
            _loading = true;
            try
            {
                _req = ScpContractRenewal.Load(_db, _contractKey, DateTime.Today);
                if (_req == null)
                {
                    XtraMessageBox.Show("The contract is not in the database any more.", "Renew Contract");
                    this.Close();
                    return;
                }
                RenewalState st = ScpContractRenewal.State(_db, _contractKey, DateTime.Today);
                this.Text = (_historyOnly ? "Renewal History - " : "Renew Contract - ") + _req.ContractNo;
                LblContract.Text = ScpContractRenewal.Summary(_req);
                LblWhy.Text = st.CanRenew ? "Can be renewed: " + st.Why
                    : "Not due for renewal: the contract has not expired and no rental meter has run its N months.";
                LoadMeterTypes();
                FillMonths();
                BuildLines();
                DtExpiry.EditValue = _req.NewExpiry.HasValue ? (object)_req.NewExpiry.Value : null;
                TxtRefNo.Text = "";
                MemoRemark.Text = "";
                LoadHistory();
                ApplyMode();
            }
            finally { _loading = false; }

            GridViewLines.CellValueChanged += new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(OnCellValueChanged);
            GridViewLines.ShowingEditor += new System.ComponentModel.CancelEventHandler(OnShowingEditor);
            RepoTick.EditValueChanged += delegate { GridViewLines.PostEditor(); };
            DtExpiry.EditValueChanged += delegate { if (!_loading) { _expiryTouched = true; _dirty = true; } };
            TxtRefNo.EditValueChanged += delegate { if (!_loading) _dirty = true; };
            MemoRemark.EditValueChanged += delegate { if (!_loading) _dirty = true; };
            CboPreviewMonth.SelectedIndexChanged += delegate { if (!_loading) RunCheck(); };
            BtnDefaultExpiry.Click += delegate { SetDefaultExpiry(); };
            BtnCheck.Click += delegate { RunCheck(); };
            BtnRenew.Click += new EventHandler(OnRenewClick);
            BtnClose.Click += delegate { this.Close(); };
            if (!_historyOnly) RunCheck();
        }

        private void ApplyMode()
        {
            bool edit = !_historyOnly;
            GridViewLines.OptionsBehavior.Editable = edit;
            DtExpiry.Properties.ReadOnly = !edit;
            TxtRefNo.Properties.ReadOnly = !edit;
            MemoRemark.Properties.ReadOnly = !edit;
            BtnDefaultExpiry.Enabled = edit;
            BtnCheck.Enabled = edit;
            BtnRenew.Visible = edit;
            CboPreviewMonth.Enabled = edit;
            if (!edit)
            {
                LblBottomHint.Text = ScpContractRenewal.CanRenewRight()
                    ? "History only. Renew from the contract screen when the contract is due for renewal."
                    : "History only: renewing needs the access right RENEW CONTRACT.";
                MemoPreview.Text = "";
            }
        }

        private void LoadMeterTypes()
        {
            DataTable t = ScpContractRenewal.RentalMeterTypes(_db);
            RepoNewType.DataSource = t;
            RepoNewTypeView.PopulateColumns(t);
            foreach (GridColumn c in RepoNewTypeView.Columns)
                c.Visible = c.FieldName == "MeterTypeCode" || c.FieldName == "Description" || c.FieldName == "ItemCode";
        }

        /// <summary>The preview month list: a few months back from the next invoice to a year ahead.</summary>
        private void FillMonths()
        {
            CboPreviewMonth.Properties.Items.Clear();
            int next = _req.PreviewYear * 100 + _req.PreviewMonth;
            int sel = 0;
            for (int k = -3; k <= 12; k++)
            {
                int p = ScpContractRenewal.PeriodAdd(next, k);
                CboPreviewMonth.Properties.Items.Add(ScpContractRenewal.MonthLabel(p));
                if (k == 0) sel = CboPreviewMonth.Properties.Items.Count - 1;
            }
            CboPreviewMonth.SelectedIndex = sel;
        }

        private int SelectedPreviewPeriod()
        {
            string s = Convert.ToString(CboPreviewMonth.EditValue ?? "").Trim();
            DateTime d;
            if (DateTime.TryParseExact(s, "MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.Year * 100 + d.Month;
            return _req.PreviewYear * 100 + _req.PreviewMonth;
        }

        // ───────────────────────────── lines ─────────────────────────────

        private void BuildLines()
        {
            _lines = new DataTable();
            _lines.Columns.Add("Idx", typeof(int));
            _lines.Columns.Add("Tick", typeof(bool));
            _lines.Columns.Add("Machine", typeof(string));
            _lines.Columns.Add("Serial", typeof(string));
            _lines.Columns.Add("OldType", typeof(string));
            _lines.Columns.Add("OldPrice", typeof(decimal));
            _lines.Columns.Add("OldN", typeof(int));
            _lines.Columns.Add("OldStart", typeof(DateTime));
            _lines.Columns.Add("OldEnd", typeof(DateTime));
            _lines.Columns.Add("PaidUpTo", typeof(string));
            _lines.Columns.Add("NewType", typeof(string));
            _lines.Columns.Add("NewPrice", typeof(decimal));
            _lines.Columns.Add("NewN", typeof(int));
            _lines.Columns.Add("NewStart", typeof(DateTime));
            _lines.Columns.Add("NewEnd", typeof(DateTime));
            _lines.Columns.Add("MachineExpiry", typeof(string));
            _lines.Columns.Add("Note", typeof(string));
            for (int i = 0; i < _req.Lines.Count; i++)
            {
                RenewalLine x = _req.Lines[i];
                DataRow r = _lines.NewRow();
                r["Idx"] = i;
                r["Tick"] = x.Tick;
                r["Machine"] = x.ServiceItemNo;
                r["Serial"] = x.SerialNumber;
                if (x.HasRental)
                {
                    r["OldType"] = x.OldMeterType;
                    r["OldPrice"] = x.OldPrice;
                    r["OldN"] = x.OldMonths;
                    if (x.OldStart.HasValue) r["OldStart"] = x.OldStart.Value;
                    if (x.OldEnd.HasValue) r["OldEnd"] = x.OldEnd.Value;
                    r["PaidUpTo"] = x.LastBilledPeriod > 0
                        ? ScpContractRenewal.MonthLabel(x.PaidUpTo) + " (" + x.LastBilledDocNo + ")"
                        : "not billed by the plug-in";
                }
                else r["PaidUpTo"] = "";
                _lines.Rows.Add(r);
                ShowNew(r, x);
            }
            GridLines.DataSource = _lines;
        }

        private void ShowNew(DataRow r, RenewalLine x)
        {
            if (x.HasRental)
            {
                r["NewType"] = x.NewMeterType;
                r["NewPrice"] = x.NewPrice;
                r["NewN"] = x.NewMonths;
                if (x.NewStart.HasValue) r["NewStart"] = x.NewStart.Value; else r["NewStart"] = DBNull.Value;
                if (x.NewEnd.HasValue) r["NewEnd"] = x.NewEnd.Value; else r["NewEnd"] = DBNull.Value;
            }
            DateTime? exp = DtExpiry.EditValue == null ? _req.NewExpiry : (DateTime?)Convert.ToDateTime(DtExpiry.EditValue);
            string after;
            if (x.ItemExpiry.HasValue)
                after = x.Tick ? (exp.HasValue ? exp.Value.ToString("dd/MM/yyyy") : "-") + " (own)" : x.ItemExpiry.Value.ToString("dd/MM/yyyy") + " (own, kept)";
            else
                after = (exp.HasValue ? exp.Value.ToString("dd/MM/yyyy") : "-") + " (contract's)";
            r["MachineExpiry"] = after;
            List<string> notes = new List<string>();
            if (!x.HasRental) notes.Add("no rental meter -- tick to carry its own expiry");
            if (x.ItemInactive) notes.Add("machine inactive");
            if (x.IsGroupItem) notes.Add("group item");
            if (x.HasWaiveMeter) notes.Add("has a rental waive meter");
            if (x.FreeMonthsLeft > 0m) notes.Add(x.FreeMonthsLeft.ToString("0.##") + " free month(s) left");
            r["Note"] = string.Join("; ", notes.ToArray());
        }

        private void OnShowingEditor(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_historyOnly) { e.Cancel = true; return; }
            DataRow r = GridViewLines.GetFocusedDataRow();
            if (r == null) return;
            RenewalLine x = _req.Lines[Convert.ToInt32(r["Idx"])];
            string f = GridViewLines.FocusedColumn == null ? "" : GridViewLines.FocusedColumn.FieldName;
            // a machine without a rental meter has nothing to renew but its own expiry
            if (!x.HasRental && f != "Tick") e.Cancel = true;
        }

        private void OnCellValueChanged(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            if (_loading) return;
            DataRow r = GridViewLines.GetDataRow(e.RowHandle);
            if (r == null) return;
            RenewalLine x = _req.Lines[Convert.ToInt32(r["Idx"])];
            _loading = true;
            try
            {
                switch (e.Column.FieldName)
                {
                    case "Tick":
                        x.Tick = r["Tick"] != DBNull.Value && Convert.ToBoolean(r["Tick"]);
                        break;
                    case "NewType":
                        x.NewMeterType = Convert.ToString(r["NewType"] ?? "").Trim();
                        break;
                    case "NewPrice":
                        x.NewPrice = r["NewPrice"] == DBNull.Value ? 0m : Convert.ToDecimal(r["NewPrice"]);
                        break;
                    case "NewN":
                        x.NewMonths = r["NewN"] == DBNull.Value ? 0 : Convert.ToInt32(r["NewN"]);
                        // RA_36 renewed for 60 months -> RA_60, when that type exists
                        x.NewMeterType = ScpContractRenewal.SuggestMeterType(_db, x.NewMeterType, x.NewMonths);
                        break;
                    case "NewStart":
                        x.NewStart = r["NewStart"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["NewStart"]).Date;
                        break;
                }
                if (!_expiryTouched)
                {
                    DateTime? d = ScpContractRenewal.DefaultExpiry(_req);
                    if (d.HasValue) DtExpiry.EditValue = d.Value;
                }
                foreach (DataRow rr in _lines.Rows) ShowNew(rr, _req.Lines[Convert.ToInt32(rr["Idx"])]);
            }
            finally { _loading = false; }
            _dirty = true;
            MemoPreview.Text = "(changed -- press Check & Preview)";
        }

        private void SetDefaultExpiry()
        {
            DateTime? d = ScpContractRenewal.DefaultExpiry(_req);
            if (!d.HasValue) { XtraMessageBox.Show("Tick a rental meter with a start and N first.", "Renew Contract"); return; }
            DtExpiry.EditValue = d.Value;
            _expiryTouched = false;
            foreach (DataRow rr in _lines.Rows) ShowNew(rr, _req.Lines[Convert.ToInt32(rr["Idx"])]);
        }

        /// <summary>The screen into the request (the lines are kept in step as they are edited).</summary>
        private void ReadScreen()
        {
            GridViewLines.CloseEditor();
            GridViewLines.UpdateCurrentRow();
            _req.NewExpiry = DtExpiry.EditValue == null ? (DateTime?)null : Convert.ToDateTime(DtExpiry.EditValue).Date;
            _req.NewRefNo = (TxtRefNo.Text ?? "").Trim();
            _req.Remark = (MemoRemark.Text ?? "").Trim();
            int p = SelectedPreviewPeriod();
            _req.PreviewYear = p / 100;
            _req.PreviewMonth = p % 100;
        }

        private RenewalCheck RunCheck()
        {
            if (_historyOnly || _req == null) return null;
            ReadScreen();
            RenewalCheck ck;
            Cursor old = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            try { ck = ScpContractRenewal.Check(_db, _req); }
            catch (Exception ex)
            {
                MemoPreview.Text = "The check failed: " + ex.Message;
                return null;
            }
            finally { Cursor.Current = old; }
            MemoPreview.Text = ck.Report();
            return ck;
        }

        private void OnRenewClick(object sender, EventArgs e)
        {
            RenewalCheck ck = RunCheck();
            if (ck == null) return;
            if (!ck.Ok)
            {
                XtraMessageBox.Show("Not renewed -- fix these first:\r\n\r\n" + string.Join("\r\n", ck.Errors.ToArray()), "Renew Contract",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string ask = "Renew " + _req.ContractNo + "?\r\n\r\n" + ck.PreviewText() +
                         (ck.Warnings.Count > 0 ? "\r\n\r\nPlease note:\r\n- " + string.Join("\r\n- ", ck.Warnings.ToArray()) : "") +
                         "\r\n\r\nThe old terms are kept in the renewal history; invoices already made are not changed.";
            if (XtraMessageBox.Show(ask, "Renew Contract", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            RenewalResult res;
            try { res = ScpContractRenewal.Apply(_db, _req, null); }
            catch (Exception ex)
            {
                XtraMessageBox.Show("The renewal could not be saved:\r\n" + ex.Message, "Renew Contract", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!res.Done)
            {
                XtraMessageBox.Show(res.Message, "Renew Contract", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Renewed = true;
            _savedOk = true;
            _dirty = false;
            XtraMessageBox.Show(res.Message, "Renew Contract", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        // ───────────────────────────── history ─────────────────────────────

        private void LoadHistory()
        {
            DataTable h = ScpContractRenewal.History(_db, _contractKey);
            GridHistory.DataSource = h;
            GridViewHistory.PopulateColumns();
            foreach (GridColumn c in GridViewHistory.Columns)
            {
                if (c.FieldName == "RenewalKey" || c.FieldName == "RenewalId" || c.FieldName == "ItemMeterKey") c.Visible = false;
                if (c.ColumnType == typeof(DateTime))
                {
                    c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                    c.DisplayFormat.FormatString = c.FieldName == "Renewed At" ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy";
                }
            }
            GridViewHistory.BestFitColumns();
            GrpHistory.Text = h.Rows.Count == 0 ? "Renewal history of this contract: none yet"
                : "Renewal history of this contract (the old terms, kept) -- " + h.Rows.Count + " row(s)";
        }

        // ───────────────────────────── close (rule 8) ─────────────────────────────

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_historyOnly || !_dirty || _savedOk) return;
            if (XtraMessageBox.Show("You have unsaved changes. Discard them and close?", "Renew Contract",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
        }
    }
}
