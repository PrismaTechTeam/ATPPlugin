using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;
using AutoCount.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Columns;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// One Rental Consolidation: its header (code, name, the invoice's customer, Ref No, billing day,
    /// line mode) and its machines. Machines are added by picking a contract and ticking its machines,
    /// so they can come from any number of contracts and customers. Save checks what
    /// <see cref="ScpRentalConsol.Validate"/> checks: the customer exists, a machine is in one
    /// consolidation only, every machine has a rental meter.
    /// </summary>
    public partial class RentalConsolEdit_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly long _key;
        private readonly bool _readOnly;
        private RentalConsol _consol;
        private DataTable _members;
        private DataTable _pick;
        private DataTable _debtors;
        private bool _dirty;
        private bool _savedOk;
        private bool _loading;

        /// <summary>The key saved, for the list to focus.</summary>
        public long SavedKey;

        public RentalConsolEdit_Form()
        {
            InitializeComponent();
        }

        public RentalConsolEdit_Form(DBSetting db, long key, bool readOnly) : this()
        {
            _db = db;
            _key = key;
            _readOnly = readOnly;
            this.FormClosing += new FormClosingEventHandler(OnFormClosing);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            if (_db == null) return;
            _loading = true;
            try
            {
                LoadLookups();
                _members = NewMemberTable();
                _pick = NewPickTable();
                this.GridMembers.DataSource = _members;
                this.GridPick.DataSource = _pick;
                if (_key > 0)
                {
                    _consol = ScpRentalConsol.Load(_db, _key);
                    if (_consol == null)
                    {
                        XtraMessageBox.Show("This consolidation no longer exists.", "Rental Consolidation");
                        this.Close();
                        return;
                    }
                }
                else
                {
                    _consol = new RentalConsol();
                    _consol.LineMode = ScpRentalConsol.LINE_PER_MACHINE;
                    _consol.Active = true;
                }
                ShowConsol();
                ApplyReadOnly();
                RefreshSummary();
            }
            finally { _loading = false; }
            WireDirtyTracking();
        }

        private void LoadLookups()
        {
            _debtors = _db.GetDataTable(
                "SELECT AccNo, ISNULL(CompanyName,'') AS CompanyName, ISNULL(Desc2,'') AS Desc2 FROM dbo.Debtor ORDER BY AccNo", false);
            this.SluDebtor.Properties.DataSource = _debtors;
            this.SluDebtor.Properties.ValueMember = "AccNo";
            this.SluDebtor.Properties.DisplayMember = "AccNo";
            this.SluDebtorView.OptionsBehavior.AutoPopulateColumns = false;
            this.SluDebtorView.Columns.Clear();
            GridColumn dNo = this.SluDebtorView.Columns.AddVisible("AccNo");
            dNo.Caption = "Debtor"; dNo.Width = 90;
            GridColumn dName = this.SluDebtorView.Columns.AddVisible("CompanyName");
            dName.Caption = "Company Name"; dName.Width = 220;
            GridColumn dDesc = this.SluDebtorView.Columns.AddVisible("Desc2");
            dDesc.Caption = "Description 2"; dDesc.Width = 260;
            this.SluDebtor.EditValueChanged += delegate { ShowDebtorName(); };

            DataTable contracts = _db.GetDataTable(
                "SELECT c.ContractKey, c.ContractNo, c.DebtorCode, ISNULL(d.CompanyName,'') AS CompanyName, ISNULL(d.Desc2,'') AS Desc2, " +
                "       (SELECT COUNT(*) FROM dbo.zSCP2_Item i WHERE i.ContractKey = c.ContractKey) AS Machines " +
                "FROM dbo.zSCP2_Contract c LEFT JOIN dbo.Debtor d ON d.AccNo = c.DebtorCode " +
                "WHERE ISNULL(c.Inactive,'N') = 'N' ORDER BY c.ContractNo", false);
            this.SluContract.Properties.DataSource = contracts;
            this.SluContract.Properties.ValueMember = "ContractKey";
            this.SluContract.Properties.DisplayMember = "ContractNo";
            this.SluContractView.OptionsBehavior.AutoPopulateColumns = false;
            this.SluContractView.Columns.Clear();
            GridColumn cNo = this.SluContractView.Columns.AddVisible("ContractNo");
            cNo.Caption = "Contract"; cNo.Width = 110;
            GridColumn cDeb = this.SluContractView.Columns.AddVisible("DebtorCode");
            cDeb.Caption = "Customer"; cDeb.Width = 90;
            GridColumn cDesc = this.SluContractView.Columns.AddVisible("Desc2");
            cDesc.Caption = "Description 2"; cDesc.Width = 260;
            GridColumn cMach = this.SluContractView.Columns.AddVisible("Machines");
            cMach.Caption = "Machines"; cMach.Width = 60;
            this.SluContract.EditValueChanged += delegate { LoadPick(); };
        }

        private static DataTable NewMemberTable()
        {
            DataTable t = new DataTable();
            t.Columns.Add("Pos", typeof(int));
            t.Columns.Add("ItemKey", typeof(long));
            t.Columns.Add("ServiceItemNo", typeof(string));
            t.Columns.Add("SerialNumber", typeof(string));
            t.Columns.Add("ContractNo", typeof(string));
            t.Columns.Add("DebtorCode", typeof(string));
            t.Columns.Add("DebtorName", typeof(string));
            t.Columns.Add("RentalMeters", typeof(string));
            t.Columns.Add("LineText", typeof(string));
            t.Columns.Add("Status", typeof(string));
            return t;
        }

        private static DataTable NewPickTable()
        {
            DataTable t = new DataTable();
            t.Columns.Add("Sel", typeof(bool));
            t.Columns.Add("ItemKey", typeof(long));
            t.Columns.Add("ServiceItemNo", typeof(string));
            t.Columns.Add("SerialNumber", typeof(string));
            t.Columns.Add("Description", typeof(string));
            t.Columns.Add("RentalMeters", typeof(string));
            t.Columns.Add("InConsol", typeof(string));
            t.Columns.Add("Row", typeof(object));
            return t;
        }

        private void ShowConsol()
        {
            this.TxtCode.EditValue = _consol.Code;
            this.TxtName.EditValue = _consol.Name;
            this.ChkActive.Checked = _consol.Active;
            this.SluDebtor.EditValue = _consol.DebtorCode.Length > 0 ? (object)_consol.DebtorCode : null;
            this.TxtRefNo.EditValue = _consol.RefNo;
            this.SpnBillingDay.EditValue = _consol.BillingDay.HasValue ? _consol.BillingDay.Value : 0;
            this.CboLineMode.SelectedIndex = _consol.LineMode == ScpRentalConsol.LINE_TOTAL ? 1 : 0;
            this.MemoNote.EditValue = _consol.Note;
            this.Text = _key > 0 ? "Rental Consolidation - " + _consol.Code + " " + _consol.Name : "Rental Consolidation - new";
            _members.Rows.Clear();
            foreach (RentalConsolMember m in _consol.Members)
            {
                DataRow r = _members.NewRow();
                r["Pos"] = _members.Rows.Count + 1;
                r["ItemKey"] = m.ItemKey;
                r["ServiceItemNo"] = m.ServiceItemNo;
                r["SerialNumber"] = m.SerialNumber;
                r["ContractNo"] = m.ContractNo;
                r["DebtorCode"] = m.DebtorCode;
                r["DebtorName"] = m.DebtorName;
                r["RentalMeters"] = m.RentalMeters;
                r["LineText"] = m.LineText;
                r["Status"] = StatusOf(m.RentalMeters, m.Inactive, m.Expiry, "");
                _members.Rows.Add(r);
            }
            ShowDebtorName();
        }

        private static string StatusOf(string rental, bool inactive, DateTime? expiry, string inOther)
        {
            if ((inOther ?? "").Length > 0) return "already in " + inOther;
            if ((rental ?? "").Trim().Length == 0) return "NO RENTAL METER";
            if (inactive) return "inactive -- not billed";
            if (expiry.HasValue && expiry.Value.Date < DateTime.Today) return "expired " + expiry.Value.ToString("dd/MM/yyyy");
            return "ok";
        }

        private void ShowDebtorName()
        {
            string acc = this.SluDebtor.EditValue == null ? "" : Convert.ToString(this.SluDebtor.EditValue).Trim();
            string name = "";
            if (acc.Length > 0 && _debtors != null)
                foreach (DataRow r in _debtors.Rows)
                    if (string.Equals(Convert.ToString(r["AccNo"]).Trim(), acc, StringComparison.OrdinalIgnoreCase))
                    {
                        name = Convert.ToString(r["CompanyName"]).Trim();
                        string d2 = Convert.ToString(r["Desc2"]).Trim();
                        if (d2.Length > 0) name += "  --  " + d2;
                        break;
                    }
            this.LblDebtorName.Text = name;
        }

        private void LoadPick()
        {
            if (_loading && _pick == null) return;
            _pick.Rows.Clear();
            long ck = this.SluContract.EditValue == null || this.SluContract.EditValue == DBNull.Value
                ? 0L : Convert.ToInt64(this.SluContract.EditValue);
            if (ck <= 0) return;
            HashSet<long> mine = MemberKeys();
            DataTable t = ScpRentalConsol.MachinesOf(_db, ck, null);
            foreach (DataRow x in t.Rows)
            {
                DataRow r = _pick.NewRow();
                long item = Convert.ToInt64(x["ItemKey"]);
                long inKey = Convert.ToInt64(x["InConsolKey"]);
                r["Sel"] = false;
                r["ItemKey"] = item;
                r["ServiceItemNo"] = Convert.ToString(x["ServiceItemNo"]);
                r["SerialNumber"] = Convert.ToString(x["SerialNumber"]);
                r["Description"] = Convert.ToString(x["Description"]);
                r["RentalMeters"] = Convert.ToString(x["RentalMeters"]);
                r["InConsol"] = mine.Contains(item) ? "this consolidation"
                    : (inKey > 0 && inKey != _consol.Key ? (Convert.ToString(x["InConsolCode"]) + " " + Convert.ToString(x["InConsolName"])).Trim() : "");
                r["Row"] = x;
                _pick.Rows.Add(r);
            }
        }

        private HashSet<long> MemberKeys()
        {
            HashSet<long> s = new HashSet<long>();
            if (_members != null)
                foreach (DataRow r in _members.Rows)
                    if (r.RowState != DataRowState.Deleted) s.Add(Convert.ToInt64(r["ItemKey"]));
            return s;
        }

        private void BtnAddTicked_Click(object sender, EventArgs e)
        {
            this.GridViewPick.PostEditor();
            this.GridViewPick.UpdateCurrentRow();
            HashSet<long> mine = MemberKeys();
            List<string> refused = new List<string>();
            int added = 0;
            foreach (DataRow p in _pick.Rows)
            {
                if (p["Sel"] == DBNull.Value || !Convert.ToBoolean(p["Sel"])) continue;
                long item = Convert.ToInt64(p["ItemKey"]);
                if (mine.Contains(item)) continue;
                string other = Convert.ToString(p["InConsol"]);
                if (Convert.ToString(p["RentalMeters"]).Trim().Length == 0)
                {
                    refused.Add(Convert.ToString(p["ServiceItemNo"]) + ": no rental meter");
                    continue;
                }
                if (other.Length > 0 && other != "this consolidation")
                {
                    refused.Add(Convert.ToString(p["ServiceItemNo"]) + ": already in " + other);
                    continue;
                }
                DataRow x = (DataRow)p["Row"];
                DataRow r = _members.NewRow();
                r["Pos"] = _members.Rows.Count + 1;
                r["ItemKey"] = item;
                r["ServiceItemNo"] = Convert.ToString(x["ServiceItemNo"]);
                r["SerialNumber"] = Convert.ToString(x["SerialNumber"]);
                r["ContractNo"] = Convert.ToString(x["ContractNo"]);
                r["DebtorCode"] = Convert.ToString(x["DebtorCode"]);
                r["DebtorName"] = Convert.ToString(x["DebtorName"]);
                r["RentalMeters"] = Convert.ToString(x["RentalMeters"]);
                r["LineText"] = "";
                bool inactive = Convert.ToInt32(x["Inactive"]) == 1;
                DateTime? exp = x["Expiry"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(x["Expiry"]);
                r["Status"] = StatusOf(Convert.ToString(x["RentalMeters"]), inactive, exp, "");
                _members.Rows.Add(r);
                mine.Add(item);
                added++;
            }
            LoadPick();
            RefreshSummary();
            if (added > 0) _dirty = true;
            if (refused.Count > 0)
                XtraMessageBox.Show("Not added:\r\n\r\n" + string.Join("\r\n", refused.ToArray()), "Rental Consolidation",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            else if (added == 0)
                XtraMessageBox.Show("Tick the machines to add first.", "Rental Consolidation");
        }

        private void BtnRemove_Click(object sender, EventArgs e)
        {
            DataRow r = FocusedMember();
            if (r == null) return;
            _members.Rows.Remove(r);
            Renumber();
            LoadPick();
            RefreshSummary();
            _dirty = true;
        }

        private void BtnUp_Click(object sender, EventArgs e) { MoveMember(-1); }

        private void BtnDown_Click(object sender, EventArgs e) { MoveMember(1); }

        private void MoveMember(int by)
        {
            DataRow r = FocusedMember();
            if (r == null) return;
            int i = _members.Rows.IndexOf(r), j = i + by;
            if (j < 0 || j >= _members.Rows.Count) return;
            object[] a = _members.Rows[i].ItemArray, b = _members.Rows[j].ItemArray;
            _members.Rows[i].ItemArray = b;
            _members.Rows[j].ItemArray = a;
            Renumber();
            this.GridViewMembers.FocusedRowHandle = this.GridViewMembers.GetRowHandle(j);
            _dirty = true;
        }

        private void Renumber()
        {
            int n = 0;
            foreach (DataRow r in _members.Rows) r["Pos"] = ++n;
        }

        private DataRow FocusedMember()
        {
            int h = this.GridViewMembers.FocusedRowHandle;
            return h < 0 ? null : this.GridViewMembers.GetDataRow(h);
        }

        private void RefreshSummary()
        {
            HashSet<string> contracts = new HashSet<string>(), customers = new HashSet<string>();
            int problems = 0;
            foreach (DataRow r in _members.Rows)
            {
                contracts.Add(Convert.ToString(r["ContractNo"]));
                customers.Add(Convert.ToString(r["DebtorCode"]));
                if (Convert.ToString(r["Status"]) != "ok") problems++;
            }
            this.LblSummary.Text = _members.Rows.Count + " machine(s) from " + contracts.Count + " contract(s), " +
                customers.Count + " customer(s): ONE rental invoice to " +
                (this.SluDebtor.EditValue == null ? "(customer?)" : Convert.ToString(this.SluDebtor.EditValue)) +
                (problems > 0 ? "  --  " + problems + " to check" : "");
        }

        private void ApplyReadOnly()
        {
            bool ro = _readOnly;
            this.TxtCode.Properties.ReadOnly = ro;
            this.TxtName.Properties.ReadOnly = ro;
            this.ChkActive.Properties.ReadOnly = ro;
            this.SluDebtor.Properties.ReadOnly = ro;
            this.TxtRefNo.Properties.ReadOnly = ro;
            this.SpnBillingDay.Properties.ReadOnly = ro;
            this.CboLineMode.Properties.ReadOnly = ro;
            this.MemoNote.Properties.ReadOnly = ro;
            this.GrpPick.Enabled = !ro;
            this.BtnRemove.Enabled = !ro;
            this.BtnUp.Enabled = !ro;
            this.BtnDown.Enabled = !ro;
            this.ColMLineText.OptionsColumn.AllowEdit = !ro;
            this.BtnSave.Enabled = !ro;
            if (ro) this.Text += "  (read only -- needs RENTAL CONSOLIDATION EDIT)";
        }

        // Rule 8: any edit after the load marks the form dirty; Close asks before throwing it away.
        private void WireDirtyTracking()
        {
            EventHandler dirty = delegate { if (!_loading) _dirty = true; };
            this.TxtCode.EditValueChanged += dirty;
            this.TxtName.EditValueChanged += dirty;
            this.ChkActive.CheckedChanged += dirty;
            this.SluDebtor.EditValueChanged += dirty;
            this.SluDebtor.EditValueChanged += delegate { RefreshSummary(); };
            this.TxtRefNo.EditValueChanged += dirty;
            this.SpnBillingDay.EditValueChanged += dirty;
            this.CboLineMode.SelectedIndexChanged += dirty;
            this.MemoNote.EditValueChanged += dirty;
            this.GridViewMembers.CellValueChanged += delegate { if (!_loading) _dirty = true; };
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_dirty || _savedOk || _readOnly) return;
            if (XtraMessageBox.Show("You have unsaved changes. Discard them and close?", "Rental Consolidation",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
        }

        private void BtnCancel_Click(object sender, EventArgs e) { this.Close(); }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (_readOnly) return;
            this.GridViewMembers.PostEditor();
            this.GridViewMembers.UpdateCurrentRow();
            RentalConsol c = new RentalConsol();
            c.Key = _consol.Key;
            c.Code = Convert.ToString(this.TxtCode.EditValue ?? "").Trim();
            c.Name = Convert.ToString(this.TxtName.EditValue ?? "").Trim();
            c.Active = this.ChkActive.Checked;
            c.DebtorCode = this.SluDebtor.EditValue == null ? "" : Convert.ToString(this.SluDebtor.EditValue).Trim();
            c.RefNo = Convert.ToString(this.TxtRefNo.EditValue ?? "").Trim();
            int day = 0;
            try { day = Convert.ToInt32(this.SpnBillingDay.Value); } catch { }
            c.BillingDay = day >= 1 ? (int?)day : null;
            c.LineMode = this.CboLineMode.SelectedIndex == 1 ? ScpRentalConsol.LINE_TOTAL : ScpRentalConsol.LINE_PER_MACHINE;
            c.Note = Convert.ToString(this.MemoNote.EditValue ?? "");
            int pos = 0;
            foreach (DataRow r in _members.Rows)
            {
                RentalConsolMember m = new RentalConsolMember();
                m.ItemKey = Convert.ToInt64(r["ItemKey"]);
                m.Pos = ++pos;
                m.LineText = Convert.ToString(r["LineText"]).Trim();
                m.ServiceItemNo = Convert.ToString(r["ServiceItemNo"]);
                c.Members.Add(m);
            }
            List<string> errs;
            try { errs = ScpRentalConsol.Validate(_db, c); }
            catch (Exception ex) { errs = new List<string>(); errs.Add("Could not check: " + ex.Message); }
            if (errs.Count > 0)
            {
                XtraMessageBox.Show("Not saved:\r\n\r\n" + string.Join("\r\n", errs.ToArray()), "Rental Consolidation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string user = "";
            try
            {
                AutoCount.Authentication.UserSession s = AutoCount.Authentication.UserSession.CurrentUserSession;
                user = s != null ? (s.LoginUserID ?? "") : "";
            }
            catch { }
            try
            {
                SavedKey = ScpRentalConsol.Save(_db, c, user);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Save failed:\r\n" + ex.Message, "Rental Consolidation", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            _savedOk = true;
            _dirty = false;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
