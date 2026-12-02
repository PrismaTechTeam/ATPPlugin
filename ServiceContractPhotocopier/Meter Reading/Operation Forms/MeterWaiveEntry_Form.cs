using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using ServiceContractPhotocopier.Classes;

namespace ServiceContractPhotocopier.MeterReading.OperationForms
{
    /// <summary>
    /// 1.5.0.17: record a waive against a meter -- date, copies, reason. Opened from the machine's
    /// Readings &amp; Waives window (the day the technician reports it) and from the billing screen
    /// (one more, at billing time). Both write the same kind of dated entry (ScpMeterWaive.Add).
    /// Built in code: there is nothing here a designer file would add.
    /// </summary>
    public class MeterWaiveEntry_Form : XtraForm
    {
        private readonly ComboBoxEdit _meter = new ComboBoxEdit();
        private readonly DateEdit _date = new DateEdit();
        private readonly TextEdit _qty = new TextEdit();
        private readonly TextEdit _reason = new TextEdit();
        private readonly List<long> _meterKeys = new List<long>();

        public long ItemMeterKey { get; private set; }
        public DateTime WaiveDate { get; private set; }
        public decimal Qty { get; private set; }
        public string Reason { get; private set; }

        /// <param name="title">What the waive is for ("CSSI 00001833").</param>
        /// <param name="meters">The machine's read meters: key -> label ("CL - COLOR COPY + PRINT").</param>
        /// <param name="preselect">The meter to start on (0 = the first).</param>
        /// <param name="defaultDate">Today when the technician reports it; the reading date at billing.</param>
        /// <param name="note">A line under the title ("Usage this period: 32").</param>
        public MeterWaiveEntry_Form(string title, IList<KeyValuePair<long, string>> meters, long preselect,
                                    DateTime defaultDate, string note)
        {
            this.Text = "Waive meter usage";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false; this.MinimizeBox = false;
            this.ClientSize = new Size(520, 250);

            LabelControl head = new LabelControl();
            head.Text = title + (string.IsNullOrEmpty(note) ? "" : "      " + note);
            head.Appearance.FontStyleDelta = FontStyle.Bold;
            head.Location = new Point(16, 14);
            this.Controls.Add(head);

            int y = 46;
            AddRow("Meter", _meter, ref y);
            int sel = 0;
            foreach (KeyValuePair<long, string> m in meters)
            {
                if (m.Key == preselect) sel = _meterKeys.Count;
                _meterKeys.Add(m.Key);
                _meter.Properties.Items.Add(m.Value);
            }
            _meter.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            if (_meterKeys.Count > 0) _meter.SelectedIndex = sel;
            _meter.Enabled = _meterKeys.Count > 1;

            AddRow("Waive date", _date, ref y);
            _date.DateTime = defaultDate.Date;
            _date.Properties.DisplayFormat.FormatString = "dd/MM/yyyy";
            _date.Properties.EditFormat.FormatString = "dd/MM/yyyy";
            _date.Properties.Mask.EditMask = "dd/MM/yyyy";

            AddRow("Copies to waive", _qty, ref y);
            _qty.Properties.Mask.MaskType = DevExpress.XtraEditors.Mask.MaskType.Numeric;
            _qty.Properties.Mask.EditMask = "n0";
            _qty.Width = 120;

            AddRow("Reason", _reason, ref y);
            _reason.Width = 360;
            _reason.Properties.MaxLength = 200;
            _reason.Properties.NullValuePrompt = "e.g. Technician test print (part change)";

            SimpleButton ok = new SimpleButton(); ok.Text = "Save waive"; ok.Size = new Size(110, 30);
            ok.Location = new Point(this.ClientSize.Width - 240, this.ClientSize.Height - 44);
            ok.Click += delegate { OnOk(); };
            SimpleButton cancel = new SimpleButton(); cancel.Text = "Cancel"; cancel.Size = new Size(110, 30);
            cancel.Location = new Point(this.ClientSize.Width - 122, this.ClientSize.Height - 44);
            cancel.DialogResult = DialogResult.Cancel;
            this.Controls.Add(ok); this.Controls.Add(cancel);
            this.AcceptButton = ok; this.CancelButton = cancel;
        }

        private void AddRow(string caption, Control editor, ref int y)
        {
            LabelControl l = new LabelControl();
            l.Text = caption;
            l.Location = new Point(16, y + 3);
            editor.Location = new Point(140, y);
            if (editor.Width < 200) editor.Width = 250;
            this.Controls.Add(l); this.Controls.Add(editor);
            y += 34;
        }

        private void OnOk()
        {
            decimal q = 0m;
            decimal.TryParse(Convert.ToString(_qty.EditValue), out q);
            string r = (_reason.Text ?? "").Trim();
            string why = ScpMeterWaive.Validate(q, r);
            if (_meter.SelectedIndex < 0) why = "Pick the meter.";
            if (why.Length > 0) { XtraMessageBox.Show(this, why, "Waive", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ItemMeterKey = _meterKeys[_meter.SelectedIndex];
            WaiveDate = _date.DateTime.Date;
            Qty = q;
            Reason = r;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
