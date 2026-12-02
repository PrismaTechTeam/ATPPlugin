using System;
using System.Data;
using System.Windows.Forms;
using AutoCount.Authentication;
using AutoCount.Data;
using DevExpress.XtraEditors;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    /// <summary>
    /// Rental Consolidation -- the list. A consolidation bills the RENTAL of several machines (from any
    /// contracts and customers) on ONE invoice to one customer, the way Master Accounting bills PPD MERSING
    /// (MR2610.0003: 26 school machines, one invoice to 3000-A0150). Each machine's copies stay on its own
    /// contract's invoice, and every rental rule still follows the machine's own contract
    /// (<see cref="ScpRentalConsol"/>). New / Edit / Delete need the right EDIT RENTAL CONSOLIDATION;
    /// without it a consolidation opens read-only.
    /// </summary>
    [AutoCount.PlugIn.MenuItem("Rental Consolidation", MenuOrder = 230, ShowAsDialog = false,
        OpenAccessRight = AccessRightsConsts.CMD_SHOW_SCP_RENTAL_CONSOL,
        VisibleAccessRight = AccessRightsConsts.CMD_SHOW_SCP_RENTAL_CONSOL)]
    [AutoCount.Application.SingleInstanceThreadForm(FormWindowState.Maximized, true)]
    public partial class RentalConsolLst_Form : XtraForm
    {
        private DBSetting _db;
        private DataTable _dt;

        public RentalConsolLst_Form()
        {
            InitializeComponent();
        }

        public RentalConsolLst_Form(UserSession userSession) : this()
        {
            if (userSession != null) _db = userSession.DBSetting;
            this.Load += new EventHandler(OnFormLoad);
        }

        public RentalConsolLst_Form(DBSetting db) : this()
        {
            _db = db;
            this.Load += new EventHandler(OnFormLoad);
        }

        private void OnFormLoad(object sender, EventArgs e)
        {
            ApplyButtonIcons();
            bool canEdit = ScpRentalConsol.CanEdit();
            this.BtnNew.Enabled = canEdit;
            this.BtnDelete.Enabled = canEdit;
            this.BtnEdit.Text = canEdit ? "Edit" : "View";
            LoadData();
        }

        private void ApplyButtonIcons()
        {
            try
            {
                float dpi = 96f;
                try { dpi = this.DeviceDpi; } catch { }
                AutoCount.Images.IAutoCountImage img =
                    AutoCount.Images.ImageHelper.GetAutoCountImage(new System.Drawing.SizeF(dpi, dpi));
                this.BtnNew.ImageOptions.Image = ScpImage.Get(img, "GetLargeImage_New");
                this.BtnEdit.ImageOptions.Image = ScpImage.Get(img, "GetLargeImage_Edit");
                this.BtnDelete.ImageOptions.Image = ScpImage.Get(img, "GetLargeImage_Delete2");
                this.BtnRefresh.ImageOptions.Image = ScpImage.Get(img, "GetLargeImage_Refresh");
                this.BtnExit.ImageOptions.Image = ScpImage.Get(img, "GetLargeImage_Close");
            }
            catch { }   // icons are cosmetic
        }

        private void LoadData()
        {
            if (_db == null) return;
            long keep = FocusedKey();
            try
            {
                _dt = _db.GetDataTable(
                    "SELECT rc.ConsolKey, rc.ConsolCode, rc.ConsolName, rc.DebtorCode, ISNULL(d.CompanyName,'') AS DebtorName, " +
                    "       rc.RefNo, rc.BillingDay, " +
                    "       CASE WHEN rc.LineMode = 'T' THEN 'One total line' ELSE 'One line per machine' END AS LineModeText, " +
                    "       rc.Active, " +
                    "       (SELECT COUNT(*) FROM dbo.zSCP2_RentalConsolItem ci WHERE ci.ConsolKey = rc.ConsolKey) AS Machines, " +
                    "       (SELECT COUNT(DISTINCT i.ContractKey) FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_Item i ON i.ItemKey = ci.ItemKey " +
                    "         WHERE ci.ConsolKey = rc.ConsolKey) AS Contracts, " +
                    "       ISNULL((SELECT SUM(CASE WHEN ISNULL(m.ChargesRate,0) <> 0 THEN m.ChargesRate ELSE ISNULL(m.MinimumCharges,0) END) " +
                    "         FROM dbo.zSCP2_RentalConsolItem ci JOIN dbo.zSCP2_ItemMeter m ON m.ItemKey = ci.ItemKey " +
                    "         WHERE ci.ConsolKey = rc.ConsolKey AND " + ScpRentalConsol.RentalMeterSql("m") + "), 0) AS MonthlyRental, " +
                    "       ISNULL(rc.ModifiedBy, rc.CreatedBy) + ' ' + CONVERT(varchar(16), ISNULL(rc.ModifiedAt, rc.CreatedAt), 120) AS Changed " +
                    "FROM dbo.zSCP2_RentalConsol rc LEFT JOIN dbo.Debtor d ON d.AccNo = rc.DebtorCode " +
                    "ORDER BY rc.ConsolCode", false);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("The consolidations could not be loaded:\r\n" + ex.Message, "Rental Consolidation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dt = new DataTable();
            }
            this.GridConsol.DataSource = _dt;
            if (keep > 0) FocusKey(keep);
        }

        private long FocusedKey()
        {
            int h = this.GridViewConsol.FocusedRowHandle;
            if (h < 0) return 0L;
            DataRow r = this.GridViewConsol.GetDataRow(h);
            return r == null ? 0L : Convert.ToInt64(r["ConsolKey"]);
        }

        private void FocusKey(long key)
        {
            for (int h = 0; h < this.GridViewConsol.RowCount; h++)
            {
                DataRow r = this.GridViewConsol.GetDataRow(h);
                if (r != null && Convert.ToInt64(r["ConsolKey"]) == key) { this.GridViewConsol.FocusedRowHandle = h; return; }
            }
        }

        private void OpenEditor(long key)
        {
            using (RentalConsolEdit_Form f = new RentalConsolEdit_Form(_db, key, !ScpRentalConsol.CanEdit()))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    LoadData();
                    if (f.SavedKey > 0) FocusKey(f.SavedKey);
                }
            }
        }

        private void BtnNew_Click(object sender, EventArgs e) { OpenEditor(0L); }

        private void BtnEdit_Click(object sender, EventArgs e)
        {
            long key = FocusedKey();
            if (key <= 0) { XtraMessageBox.Show("Pick a consolidation first.", "Rental Consolidation"); return; }
            OpenEditor(key);
        }

        private void GridViewConsol_DoubleClick(object sender, EventArgs e)
        {
            long key = FocusedKey();
            if (key > 0) OpenEditor(key);
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            long key = FocusedKey();
            if (key <= 0) return;
            if (!ScpRentalConsol.CanEdit()) return;
            DataRow r = this.GridViewConsol.GetDataRow(this.GridViewConsol.FocusedRowHandle);
            string what = Convert.ToString(r["ConsolCode"]) + " " + Convert.ToString(r["ConsolName"]);
            if (XtraMessageBox.Show("Delete the consolidation " + what + "?\r\n\r\n" +
                    "Its machines' rentals go back to their own contracts' invoices from the next Generate. " +
                    "Invoices already made stay as they are. To stop it only for a while, untick Active instead.",
                    "Rental Consolidation", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                ScpRentalConsol.Delete(_db, key);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show("Delete failed:\r\n" + ex.Message, "Rental Consolidation", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            LoadData();
        }

        private void BtnRefresh_Click(object sender, EventArgs e) { LoadData(); }

        private void BtnExit_Click(object sender, EventArgs e) { this.Close(); }
    }
}
