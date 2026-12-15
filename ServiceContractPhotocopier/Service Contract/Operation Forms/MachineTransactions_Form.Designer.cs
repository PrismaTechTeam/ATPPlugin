namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    partial class MachineTransactions_Form
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.PanelTop = new DevExpress.XtraEditors.PanelControl();
            this.LblMachine = new DevExpress.XtraEditors.LabelControl();
            this.TabMain = new DevExpress.XtraTab.XtraTabControl();
            this.TabInvoices = new DevExpress.XtraTab.XtraTabPage();
            this.GridInvoices = new DevExpress.XtraGrid.GridControl();
            this.GridViewInvoices = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.TabUsage = new DevExpress.XtraTab.XtraTabPage();
            this.GridUsage = new DevExpress.XtraGrid.GridControl();
            this.GridViewUsage = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.TabRental = new DevExpress.XtraTab.XtraTabPage();
            this.GridRental = new DevExpress.XtraGrid.GridControl();
            this.GridViewRental = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.LblRental = new DevExpress.XtraEditors.LabelControl();
            this.PanelBottom = new DevExpress.XtraEditors.PanelControl();
            this.ChkHideOther = new DevExpress.XtraEditors.CheckEdit();
            this.LblHint = new DevExpress.XtraEditors.LabelControl();
            this.BtnOpenInvoice = new DevExpress.XtraEditors.SimpleButton();
            this.BtnClose = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).BeginInit();
            this.PanelTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.TabMain)).BeginInit();
            this.TabMain.SuspendLayout();
            this.TabInvoices.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridInvoices)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewInvoices)).BeginInit();
            this.TabUsage.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridUsage)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewUsage)).BeginInit();
            this.TabRental.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridRental)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewRental)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).BeginInit();
            this.PanelBottom.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.ChkHideOther.Properties)).BeginInit();
            this.SuspendLayout();
            //
            // PanelTop
            //
            this.PanelTop.Appearance.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(245)))));
            this.PanelTop.Appearance.Options.UseBackColor = true;
            this.PanelTop.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            this.PanelTop.Controls.Add(this.LblMachine);
            this.PanelTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelTop.Location = new System.Drawing.Point(0, 0);
            this.PanelTop.Name = "PanelTop";
            this.PanelTop.Size = new System.Drawing.Size(1180, 58);
            this.PanelTop.TabIndex = 0;
            //
            // LblMachine
            //
            this.LblMachine.AllowHtmlString = true;
            this.LblMachine.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.LblMachine.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
            this.LblMachine.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            this.LblMachine.Appearance.Options.UseTextOptions = true;
            this.LblMachine.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblMachine.Location = new System.Drawing.Point(10, 8);
            this.LblMachine.Name = "LblMachine";
            this.LblMachine.Size = new System.Drawing.Size(1160, 44);
            this.LblMachine.TabIndex = 0;
            this.LblMachine.Text = "Loading...";
            this.LblMachine.UseMnemonic = false;
            //
            // TabMain
            //
            this.TabMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.TabMain.Location = new System.Drawing.Point(0, 58);
            this.TabMain.Name = "TabMain";
            this.TabMain.SelectedTabPage = this.TabInvoices;
            this.TabMain.Size = new System.Drawing.Size(1180, 538);
            this.TabMain.TabIndex = 1;
            this.TabMain.TabPages.AddRange(new DevExpress.XtraTab.XtraTabPage[] {
            this.TabInvoices,
            this.TabUsage,
            this.TabRental});
            //
            // TabInvoices
            //
            this.TabInvoices.Controls.Add(this.GridInvoices);
            this.TabInvoices.Name = "TabInvoices";
            this.TabInvoices.Size = new System.Drawing.Size(1178, 513);
            this.TabInvoices.Text = "1. Invoices";
            //
            // GridInvoices
            //
            this.GridInvoices.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridInvoices.Location = new System.Drawing.Point(0, 0);
            this.GridInvoices.MainView = this.GridViewInvoices;
            this.GridInvoices.Name = "GridInvoices";
            this.GridInvoices.Size = new System.Drawing.Size(1178, 513);
            this.GridInvoices.TabIndex = 0;
            this.GridInvoices.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewInvoices});
            //
            // GridViewInvoices
            //
            this.GridViewInvoices.GridControl = this.GridInvoices;
            this.GridViewInvoices.Name = "GridViewInvoices";
            this.GridViewInvoices.OptionsBehavior.Editable = false;
            this.GridViewInvoices.OptionsSelection.MultiSelect = true;
            this.GridViewInvoices.OptionsView.ColumnAutoWidth = false;
            this.GridViewInvoices.OptionsView.ShowAutoFilterRow = true;
            this.GridViewInvoices.OptionsView.ShowFooter = true;
            this.GridViewInvoices.CustomSummaryCalculate += new DevExpress.Data.CustomSummaryEventHandler(this.View_CustomSummaryCalculate);
            this.GridViewInvoices.DoubleClick += new System.EventHandler(this.View_DoubleClick);
            //
            // TabUsage
            //
            this.TabUsage.Controls.Add(this.GridUsage);
            this.TabUsage.Name = "TabUsage";
            this.TabUsage.Size = new System.Drawing.Size(1178, 513);
            this.TabUsage.Text = "2. Meter Usage";
            //
            // GridUsage
            //
            this.GridUsage.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridUsage.Location = new System.Drawing.Point(0, 0);
            this.GridUsage.MainView = this.GridViewUsage;
            this.GridUsage.Name = "GridUsage";
            this.GridUsage.Size = new System.Drawing.Size(1178, 513);
            this.GridUsage.TabIndex = 0;
            this.GridUsage.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewUsage});
            //
            // GridViewUsage
            //
            this.GridViewUsage.GridControl = this.GridUsage;
            this.GridViewUsage.Name = "GridViewUsage";
            this.GridViewUsage.OptionsBehavior.Editable = false;
            this.GridViewUsage.OptionsSelection.MultiSelect = true;
            this.GridViewUsage.OptionsView.ColumnAutoWidth = false;
            this.GridViewUsage.OptionsView.ShowAutoFilterRow = true;
            this.GridViewUsage.OptionsView.ShowFooter = true;
            this.GridViewUsage.CustomSummaryCalculate += new DevExpress.Data.CustomSummaryEventHandler(this.View_CustomSummaryCalculate);
            this.GridViewUsage.DoubleClick += new System.EventHandler(this.View_DoubleClick);
            //
            // TabRental
            //
            this.TabRental.Controls.Add(this.GridRental);
            this.TabRental.Controls.Add(this.LblRental);
            this.TabRental.Name = "TabRental";
            this.TabRental.Size = new System.Drawing.Size(1178, 513);
            this.TabRental.Text = "3. Rental";
            //
            // GridRental
            //
            this.GridRental.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridRental.Location = new System.Drawing.Point(0, 32);
            this.GridRental.MainView = this.GridViewRental;
            this.GridRental.Name = "GridRental";
            this.GridRental.Size = new System.Drawing.Size(1178, 481);
            this.GridRental.TabIndex = 1;
            this.GridRental.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewRental});
            //
            // GridViewRental
            //
            this.GridViewRental.GridControl = this.GridRental;
            this.GridViewRental.Name = "GridViewRental";
            this.GridViewRental.OptionsBehavior.Editable = false;
            this.GridViewRental.OptionsSelection.MultiSelect = true;
            this.GridViewRental.OptionsView.ColumnAutoWidth = false;
            this.GridViewRental.OptionsView.ShowAutoFilterRow = true;
            this.GridViewRental.OptionsView.ShowFooter = true;
            this.GridViewRental.CustomSummaryCalculate += new DevExpress.Data.CustomSummaryEventHandler(this.View_CustomSummaryCalculate);
            this.GridViewRental.DoubleClick += new System.EventHandler(this.View_DoubleClick);
            //
            // LblRental
            //
            this.LblRental.AllowHtmlString = true;
            this.LblRental.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            this.LblRental.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            this.LblRental.Appearance.Options.UseTextOptions = true;
            this.LblRental.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblRental.Dock = System.Windows.Forms.DockStyle.Top;
            this.LblRental.Location = new System.Drawing.Point(0, 0);
            this.LblRental.Name = "LblRental";
            this.LblRental.Padding = new System.Windows.Forms.Padding(8, 0, 8, 0);
            this.LblRental.Size = new System.Drawing.Size(1178, 32);
            this.LblRental.TabIndex = 0;
            this.LblRental.UseMnemonic = false;
            //
            // PanelBottom
            //
            this.PanelBottom.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            this.PanelBottom.Controls.Add(this.ChkHideOther);
            this.PanelBottom.Controls.Add(this.LblHint);
            this.PanelBottom.Controls.Add(this.BtnOpenInvoice);
            this.PanelBottom.Controls.Add(this.BtnClose);
            this.PanelBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelBottom.Location = new System.Drawing.Point(0, 596);
            this.PanelBottom.Name = "PanelBottom";
            this.PanelBottom.Size = new System.Drawing.Size(1180, 44);
            this.PanelBottom.TabIndex = 2;
            //
            // ChkHideOther
            //
            this.ChkHideOther.EditValue = true;
            this.ChkHideOther.Location = new System.Drawing.Point(8, 12);
            this.ChkHideOther.Name = "ChkHideOther";
            this.ChkHideOther.Properties.Caption = "Hide the other machines' lines of a group bill";
            this.ChkHideOther.Size = new System.Drawing.Size(290, 20);
            this.ChkHideOther.TabIndex = 0;
            this.ChkHideOther.CheckedChanged += new System.EventHandler(this.ChkHideOther_CheckedChanged);
            //
            // LblHint
            //
            this.LblHint.Appearance.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(110)))), ((int)(((byte)(110)))), ((int)(((byte)(110)))));
            this.LblHint.Appearance.Options.UseForeColor = true;
            this.LblHint.Location = new System.Drawing.Point(308, 15);
            this.LblHint.Name = "LblHint";
            this.LblHint.Size = new System.Drawing.Size(640, 13);
            this.LblHint.TabIndex = 3;
            this.LblHint.Text = "Double-click a row (or Open Invoice) to open its invoice.  Right-click a column header to export, print or choose columns.";
            //
            // BtnOpenInvoice
            //
            this.BtnOpenInvoice.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnOpenInvoice.Location = new System.Drawing.Point(958, 8);
            this.BtnOpenInvoice.Name = "BtnOpenInvoice";
            this.BtnOpenInvoice.Size = new System.Drawing.Size(110, 28);
            this.BtnOpenInvoice.TabIndex = 1;
            this.BtnOpenInvoice.Text = "Open Invoice";
            this.BtnOpenInvoice.Click += new System.EventHandler(this.BtnOpenInvoice_Click);
            //
            // BtnClose
            //
            this.BtnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnClose.Location = new System.Drawing.Point(1074, 8);
            this.BtnClose.Name = "BtnClose";
            this.BtnClose.Size = new System.Drawing.Size(96, 28);
            this.BtnClose.TabIndex = 2;
            this.BtnClose.Text = "Close";
            this.BtnClose.Click += new System.EventHandler(this.BtnClose_Click);
            //
            // MachineTransactions_Form
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1180, 640);
            this.Controls.Add(this.TabMain);
            this.Controls.Add(this.PanelBottom);
            this.Controls.Add(this.PanelTop);
            this.KeyPreview = true;
            this.MinimizeBox = false;
            this.Name = "MachineTransactions_Form";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Machine Transactions";
            this.Load += new System.EventHandler(this.MachineTransactions_Form_Load);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.Form_KeyDown);
            ((System.ComponentModel.ISupportInitialize)(this.ChkHideOther.Properties)).EndInit();
            this.PanelBottom.ResumeLayout(false);
            this.PanelBottom.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewRental)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridRental)).EndInit();
            this.TabRental.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GridViewUsage)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridUsage)).EndInit();
            this.TabUsage.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GridViewInvoices)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridInvoices)).EndInit();
            this.TabInvoices.ResumeLayout(false);
            this.TabMain.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.TabMain)).EndInit();
            this.PanelTop.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).EndInit();
            this.ResumeLayout(false);
        }

        #endregion

        private DevExpress.XtraEditors.PanelControl PanelTop;
        private DevExpress.XtraEditors.LabelControl LblMachine;
        private DevExpress.XtraTab.XtraTabControl TabMain;
        private DevExpress.XtraTab.XtraTabPage TabInvoices;
        private DevExpress.XtraGrid.GridControl GridInvoices;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewInvoices;
        private DevExpress.XtraTab.XtraTabPage TabUsage;
        private DevExpress.XtraGrid.GridControl GridUsage;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewUsage;
        private DevExpress.XtraTab.XtraTabPage TabRental;
        private DevExpress.XtraGrid.GridControl GridRental;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewRental;
        private DevExpress.XtraEditors.LabelControl LblRental;
        private DevExpress.XtraEditors.PanelControl PanelBottom;
        private DevExpress.XtraEditors.CheckEdit ChkHideOther;
        private DevExpress.XtraEditors.LabelControl LblHint;
        private DevExpress.XtraEditors.SimpleButton BtnOpenInvoice;
        private DevExpress.XtraEditors.SimpleButton BtnClose;
    }
}
