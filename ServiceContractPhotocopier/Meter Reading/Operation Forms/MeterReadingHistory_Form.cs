using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using AutoCount.Data;
using DevExpress.XtraEditors;

namespace ServiceContractPhotocopier.MeterReading.OperationForms
{
    /// <summary>
    /// Reading History for ONE machine — the immutable zSCP2_MeterReadingLog trail that explains
    /// how each invoice amount was produced. INVOICE rows for the invoice the user came from are
    /// highlighted green; INVOICE-DELETED rows show light red.
    /// </summary>
    public partial class MeterReadingHistory_Form : XtraForm
    {
        private readonly DBSetting _db;
        private readonly string _highlightDocNo;
        private long _itemKey;
        private string _itemLabel = "";

        public MeterReadingHistory_Form()
        {
            InitializeComponent();
        }

        public MeterReadingHistory_Form(DBSetting db, long itemKey, string serviceItemNo,
            string serial, string highlightDocNo) : this()
        {
            _db = db;
            _highlightDocNo = (highlightDocNo ?? "").Trim();
            _itemKey = itemKey;
            _itemLabel = serviceItemNo + (string.IsNullOrEmpty(serial) ? "" : "  S/N: " + serial);
            AddWaiveButtons();
            // Solid green header (the skin's gradient washes the white title out otherwise).
            this.PanelTop.LookAndFeel.UseDefaultLookAndFeel = false;
            this.PanelTop.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
            this.LblTitle.Text = "Reading History   " + serviceItemNo +
                (string.IsNullOrEmpty(serial) ? "" : "      S/N: " + serial);
            this.GridViewHist.RowStyle +=
                new DevExpress.XtraGrid.Views.Grid.RowStyleEventHandler(GridViewHist_RowStyle);
            LoadHistory(itemKey);
        }

        private void LoadHistory(long itemKey)
        {
            try
            {
                DataTable dt = _db.GetDataTable(
                    "SELECT im.MeterTypeCode, im.MeterRole, " +
                    "RIGHT('0' + CAST(l.PeriodMonth AS VARCHAR(2)), 2) + '/' + CAST(l.PeriodYear AS VARCHAR(4)) AS Period, " +
                    "l.LastReading, l.Reading, l.[Usage], l.UnitPrice, l.MinCharges, l.FOCQty, l.RebatePct, l.Charge, " +
                    // 1.5.0.17: what was waived and why, what was billed, the remark, who set them.
                    "l.WaiveQty, l.BilledQty, l.WaiveReason, l.EntryRemark, l.EditedBy, " +
                    "l.ReadingDate, l.Source, l.DocNo, l.CreatedAt, l.CreatedBy, CAST(NULL AS bigint) AS WaiveKey " +
                    "FROM dbo.zSCP2_MeterReadingLog l " +
                    "JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = l.ItemMeterKey " +
                    "WHERE im.ItemKey = " + itemKey + " " +
                    // 1.5.0.17: the waive entries, in the same list -- who, when, why, and where each went.
                    "UNION ALL " +
                    "SELECT im.MeterTypeCode, im.MeterRole, " +
                    "CASE WHEN w.PeriodMonth IS NULL THEN '' ELSE RIGHT('0' + CAST(w.PeriodMonth AS VARCHAR(2)), 2) + '/' + CAST(w.PeriodYear AS VARCHAR(4)) END, " +
                    "NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, " +
                    "w.Qty, NULL, w.Reason, " +
                    "CASE WHEN w.Cancelled = 'Y' THEN 'Cancelled by ' + ISNULL(w.CancelledBy,'') + ' ' + " +
                    "  ISNULL(CONVERT(VARCHAR(16), w.CancelledAt, 120),'') + ': ' + ISNULL(w.CancelReason,'') " +
                    "  WHEN ISNULL(w.InvoicedDocNo,'') <> '' THEN 'Waived ' + CAST(CAST(ISNULL(w.AppliedQty,0) AS INT) AS VARCHAR(20)) + ' on ' + w.InvoicedDocNo " +
                    "  WHEN w.CarriedFromKey IS NOT NULL THEN 'Remainder carried from waive #' + CAST(w.CarriedFromKey AS VARCHAR(20)) ELSE 'Open' END, " +
                    "w.CreatedBy, CAST(w.WaiveDate AS DATETIME), " +
                    "CASE WHEN w.Cancelled = 'Y' THEN 'WAIVE-CANCELLED' WHEN ISNULL(w.InvoicedDocNo,'') <> '' THEN 'WAIVE-BILLED' ELSE 'WAIVE-OPEN' END, " +
                    "ISNULL(w.InvoicedDocNo,''), w.CreatedAt, w.CreatedBy, w.WaiveKey " +
                    "FROM dbo.zSCP2_MeterWaive w " +
                    "JOIN dbo.zSCP2_ItemMeter im ON im.ItemMeterKey = w.ItemMeterKey " +
                    "WHERE im.ItemKey = " + itemKey + " " +
                    "ORDER BY 20 DESC", false);
                this.GridHist.DataSource = dt;
                AddNotesColumns();
            }
            catch (Exception ex)
            { XtraMessageBox.Show("Load history failed:\r\n" + ex.Message, "Reading History"); }
        }

        /// <summary>1.5.0.17: the waive / billed / remark columns, placed right after Usage so the line
        /// reads actual, waived, billed. Added in code: the designer's columns stay as they were.</summary>
        private void AddNotesColumns()
        {
            if (this.GridViewHist.Columns["WaiveQty"] != null) return;
            int at = this.ColUsage != null ? this.ColUsage.VisibleIndex + 1 : this.GridViewHist.Columns.Count;
            string[][] cols = {
                new[] { "WaiveQty", "Waived", "70", "n0" },
                new[] { "BilledQty", "Billed Qty", "80", "n0" },
                new[] { "WaiveReason", "Waive Reason", "170", "" },
                new[] { "EntryRemark", "Remark / Override Reason", "180", "" },
                new[] { "EditedBy", "Waived / Edited By", "110", "" } };
            foreach (string[] c in cols)
            {
                DevExpress.XtraGrid.Columns.GridColumn g = this.GridViewHist.Columns.AddField(c[0]);
                g.Caption = c[1];
                g.Width = int.Parse(c[2]);
                g.OptionsColumn.AllowEdit = false;
                if (c[3].Length > 0)
                {
                    g.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                    g.DisplayFormat.FormatString = c[3];
                }
                g.VisibleIndex = at++;
            }
        }

        /// <summary>1.5.0.17: Add Waive / Cancel Waive beside Close -- the day the technician reports
        /// test prints, admin records them here and the next bill takes them off. Needs the
        /// "Waive meter usage" access right.</summary>
        private void AddWaiveButtons()
        {
            bool can = ServiceContractPhotocopier.Classes.ScpMeterWaive.CanWaive();
            SimpleButton add = new SimpleButton();
            add.Text = "Add Waive...";
            add.Size = new Size(120, 30);
            add.Location = new Point(12, (this.PanelBottom.Height - 30) / 2);
            add.Enabled = can;
            add.ToolTip = can ? "Record copies not to be billed (test prints, ...), with the date and the reason"
                              : "Needs the access right \"Waive meter usage\"";
            add.Click += delegate { AddWaive(); };
            SimpleButton cancel = new SimpleButton();
            cancel.Text = "Cancel Waive...";
            cancel.Size = new Size(130, 30);
            cancel.Location = new Point(140, (this.PanelBottom.Height - 30) / 2);
            cancel.Enabled = can;
            cancel.ToolTip = "Cancel the selected OPEN waive entry, with a reason (entries are never deleted)";
            cancel.Click += delegate { CancelWaive(); };
            this.PanelBottom.Controls.Add(add);
            this.PanelBottom.Controls.Add(cancel);
        }

        private void AddWaive()
        {
            System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long, string>> meters =
                new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<long, string>>();
            try
            {
                // The machine's READ meters: a rental, a minimum or a waive meter has no copies to waive.
                DataTable t = _db.GetDataTable(
                    "SELECT m.ItemMeterKey, m.MeterRole, m.MeterTypeCode, ISNULL(mt.[Description],'') AS D " +
                    "FROM dbo.zSCP2_ItemMeter m LEFT JOIN dbo.zSCP_MeterType mt ON mt.MeterTypeCode = m.MeterTypeCode " +
                    "WHERE m.ItemKey = " + _itemKey + " AND ISNULL(mt.IsFlatCharge,'N') <> 'Y' AND ISNULL(mt.IsRentalWaive,'N') <> 'Y' " +
                    "ORDER BY m.ItemMeterKey", false);
                foreach (DataRow r in t.Rows)
                    meters.Add(new System.Collections.Generic.KeyValuePair<long, string>(
                        Convert.ToInt64(r["ItemMeterKey"]),
                        Convert.ToString(r["MeterRole"]) + " - " + Convert.ToString(r["MeterTypeCode"]) + "  " + Convert.ToString(r["D"])));
            }
            catch (Exception ex) { XtraMessageBox.Show("Could not read the meters:\r\n" + ex.Message, "Waive"); return; }
            if (meters.Count == 0) { XtraMessageBox.Show("This machine has no read meter to waive.", "Waive"); return; }
            using (MeterWaiveEntry_Form f = new MeterWaiveEntry_Form(_itemLabel, meters, 0, DateTime.Today, ""))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ServiceContractPhotocopier.Classes.ScpMeterWaive.Add(_db, f.ItemMeterKey, f.WaiveDate, f.Qty, f.Reason,
                        ServiceContractPhotocopier.Classes.ScpMeterWaive.SOURCE_METER);
                }
                catch (Exception ex) { XtraMessageBox.Show("The waive was not saved:\r\n" + ex.Message, "Waive"); return; }
            }
            LoadHistory(_itemKey);
        }

        private void CancelWaive()
        {
            DataRow r = this.GridViewHist.GetDataRow(this.GridViewHist.FocusedRowHandle);
            if (r == null || r["WaiveKey"] == DBNull.Value || Convert.ToString(r["Source"]) != "WAIVE-OPEN")
            {
                XtraMessageBox.Show("Select an OPEN waive entry (Source WAIVE-OPEN). One already billed belongs to its invoice.", "Cancel Waive");
                return;
            }
            string why = XtraInputBox.Show(this, "Why is this waive of " + Convert.ToDecimal(r["WaiveQty"]).ToString("n0") +
                " cancelled?", "Cancel Waive", "");
            if (string.IsNullOrWhiteSpace(why)) return;
            string err = ServiceContractPhotocopier.Classes.ScpMeterWaive.Cancel(_db, Convert.ToInt64(r["WaiveKey"]), why);
            if (err.Length > 0) XtraMessageBox.Show(err, "Cancel Waive");
            LoadHistory(_itemKey);
        }

        // Green = the INVOICE rows behind the invoice the user double-clicked from (or any invoice
        // row when none was passed); light red = readings rolled back by an invoice deletion.
        private void GridViewHist_RowStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs e)
        {
            if (e.RowHandle < 0) return;
            string src = Convert.ToString(this.GridViewHist.GetRowCellValue(e.RowHandle, "Source") ?? "");
            string doc = Convert.ToString(this.GridViewHist.GetRowCellValue(e.RowHandle, "DocNo") ?? "").Trim();
            if (src == "INVOICE" && (_highlightDocNo.Length == 0 || string.Equals(doc, _highlightDocNo, StringComparison.OrdinalIgnoreCase)))
            {
                e.Appearance.BackColor = Color.FromArgb(200, 230, 201);
                e.Appearance.Options.UseBackColor = true;
                e.Appearance.FontStyleDelta = FontStyle.Bold;
            }
            else if (src == "INVOICE-DELETED")
            {
                e.Appearance.BackColor = Color.FromArgb(255, 224, 224);
                e.Appearance.Options.UseBackColor = true;
            }
            else if (src.StartsWith("WAIVE"))
            {
                // 1.5.0.17: waive entries -- amber while open, grey once billed or cancelled.
                e.Appearance.BackColor = src == "WAIVE-OPEN" ? Color.FromArgb(255, 243, 205) : Color.FromArgb(238, 238, 238);
                e.Appearance.Options.UseBackColor = true;
            }
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
