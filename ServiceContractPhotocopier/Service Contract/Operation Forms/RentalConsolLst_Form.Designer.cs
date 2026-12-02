namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    partial class RentalConsolLst_Form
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
            this.BtnNew = new DevExpress.XtraEditors.SimpleButton();
            this.BtnEdit = new DevExpress.XtraEditors.SimpleButton();
            this.BtnDelete = new DevExpress.XtraEditors.SimpleButton();
            this.BtnRefresh = new DevExpress.XtraEditors.SimpleButton();
            this.BtnExit = new DevExpress.XtraEditors.SimpleButton();
            this.LblHint = new DevExpress.XtraEditors.LabelControl();
            this.GridConsol = new DevExpress.XtraGrid.GridControl();
            this.GridViewConsol = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.ColCode = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColName = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColDebtor = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColDebtorName = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColRefNo = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColBillingDay = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColLineMode = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColActive = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColMachines = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColContracts = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColMonthly = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColModified = new DevExpress.XtraGrid.Columns.GridColumn();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).BeginInit();
            this.PanelTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridConsol)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewConsol)).BeginInit();
            this.SuspendLayout();
            //
            // PanelTop
            //
            this.PanelTop.Controls.Add(this.BtnNew);
            this.PanelTop.Controls.Add(this.BtnEdit);
            this.PanelTop.Controls.Add(this.BtnDelete);
            this.PanelTop.Controls.Add(this.BtnRefresh);
            this.PanelTop.Controls.Add(this.BtnExit);
            this.PanelTop.Controls.Add(this.LblHint);
            this.PanelTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelTop.Location = new System.Drawing.Point(0, 0);
            this.PanelTop.Name = "PanelTop";
            this.PanelTop.Size = new System.Drawing.Size(1100, 58);
            this.PanelTop.TabIndex = 0;
            //
            // BtnNew
            //
            this.BtnNew.Location = new System.Drawing.Point(8, 8);
            this.BtnNew.Name = "BtnNew";
            this.BtnNew.Size = new System.Drawing.Size(90, 42);
            this.BtnNew.TabIndex = 0;
            this.BtnNew.Text = "New";
            this.BtnNew.Click += new System.EventHandler(this.BtnNew_Click);
            //
            // BtnEdit
            //
            this.BtnEdit.Location = new System.Drawing.Point(102, 8);
            this.BtnEdit.Name = "BtnEdit";
            this.BtnEdit.Size = new System.Drawing.Size(90, 42);
            this.BtnEdit.TabIndex = 1;
            this.BtnEdit.Text = "Edit";
            this.BtnEdit.Click += new System.EventHandler(this.BtnEdit_Click);
            //
            // BtnDelete
            //
            this.BtnDelete.Location = new System.Drawing.Point(196, 8);
            this.BtnDelete.Name = "BtnDelete";
            this.BtnDelete.Size = new System.Drawing.Size(90, 42);
            this.BtnDelete.TabIndex = 2;
            this.BtnDelete.Text = "Delete";
            this.BtnDelete.Click += new System.EventHandler(this.BtnDelete_Click);
            //
            // BtnRefresh
            //
            this.BtnRefresh.Location = new System.Drawing.Point(290, 8);
            this.BtnRefresh.Name = "BtnRefresh";
            this.BtnRefresh.Size = new System.Drawing.Size(90, 42);
            this.BtnRefresh.TabIndex = 3;
            this.BtnRefresh.Text = "Refresh";
            this.BtnRefresh.Click += new System.EventHandler(this.BtnRefresh_Click);
            //
            // BtnExit
            //
            this.BtnExit.Location = new System.Drawing.Point(384, 8);
            this.BtnExit.Name = "BtnExit";
            this.BtnExit.Size = new System.Drawing.Size(90, 42);
            this.BtnExit.TabIndex = 4;
            this.BtnExit.Text = "Exit";
            this.BtnExit.Click += new System.EventHandler(this.BtnExit_Click);
            //
            // LblHint
            //
            this.LblHint.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.LblHint.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            this.LblHint.Appearance.Options.UseTextOptions = true;
            this.LblHint.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblHint.Location = new System.Drawing.Point(490, 8);
            this.LblHint.Name = "LblHint";
            this.LblHint.Size = new System.Drawing.Size(600, 42);
            this.LblHint.TabIndex = 5;
            this.LblHint.Text = "A Rental Consolidation bills the RENTAL of several machines on ONE invoice to one customer (e.g. PPD MERSI" +
    "NG). Each machine's copies stay on its own contract's invoice. Every rental rule still follows the machine's own contract.";
            //
            // GridConsol
            //
            this.GridConsol.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridConsol.Location = new System.Drawing.Point(0, 58);
            this.GridConsol.MainView = this.GridViewConsol;
            this.GridConsol.Name = "GridConsol";
            this.GridConsol.Size = new System.Drawing.Size(1100, 492);
            this.GridConsol.TabIndex = 1;
            this.GridConsol.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewConsol});
            //
            // GridViewConsol
            //
            this.GridViewConsol.Columns.AddRange(new DevExpress.XtraGrid.Columns.GridColumn[] {
            this.ColCode,
            this.ColName,
            this.ColDebtor,
            this.ColDebtorName,
            this.ColRefNo,
            this.ColBillingDay,
            this.ColLineMode,
            this.ColActive,
            this.ColMachines,
            this.ColContracts,
            this.ColMonthly,
            this.ColModified});
            this.GridViewConsol.GridControl = this.GridConsol;
            this.GridViewConsol.Name = "GridViewConsol";
            this.GridViewConsol.OptionsBehavior.Editable = false;
            this.GridViewConsol.OptionsView.ShowAutoFilterRow = true;
            this.GridViewConsol.OptionsView.ShowGroupPanel = false;
            this.GridViewConsol.DoubleClick += new System.EventHandler(this.GridViewConsol_DoubleClick);
            //
            // ColCode
            //
            this.ColCode.Caption = "Code";
            this.ColCode.FieldName = "ConsolCode";
            this.ColCode.Name = "ColCode";
            this.ColCode.Visible = true;
            this.ColCode.VisibleIndex = 0;
            this.ColCode.Width = 110;
            //
            // ColName
            //
            this.ColName.Caption = "Name";
            this.ColName.FieldName = "ConsolName";
            this.ColName.Name = "ColName";
            this.ColName.Visible = true;
            this.ColName.VisibleIndex = 1;
            this.ColName.Width = 170;
            //
            // ColDebtor
            //
            this.ColDebtor.Caption = "Invoice Customer";
            this.ColDebtor.FieldName = "DebtorCode";
            this.ColDebtor.Name = "ColDebtor";
            this.ColDebtor.Visible = true;
            this.ColDebtor.VisibleIndex = 2;
            this.ColDebtor.Width = 95;
            //
            // ColDebtorName
            //
            this.ColDebtorName.Caption = "Customer Name";
            this.ColDebtorName.FieldName = "DebtorName";
            this.ColDebtorName.Name = "ColDebtorName";
            this.ColDebtorName.Visible = true;
            this.ColDebtorName.VisibleIndex = 3;
            this.ColDebtorName.Width = 190;
            //
            // ColRefNo
            //
            this.ColRefNo.Caption = "Ref No";
            this.ColRefNo.FieldName = "RefNo";
            this.ColRefNo.Name = "ColRefNo";
            this.ColRefNo.Visible = true;
            this.ColRefNo.VisibleIndex = 4;
            this.ColRefNo.Width = 130;
            //
            // ColBillingDay
            //
            this.ColBillingDay.Caption = "Billing Day";
            this.ColBillingDay.FieldName = "BillingDay";
            this.ColBillingDay.Name = "ColBillingDay";
            this.ColBillingDay.Visible = true;
            this.ColBillingDay.VisibleIndex = 5;
            this.ColBillingDay.Width = 65;
            //
            // ColLineMode
            //
            this.ColLineMode.Caption = "Lines";
            this.ColLineMode.FieldName = "LineModeText";
            this.ColLineMode.Name = "ColLineMode";
            this.ColLineMode.Visible = true;
            this.ColLineMode.VisibleIndex = 6;
            this.ColLineMode.Width = 110;
            //
            // ColActive
            //
            this.ColActive.Caption = "Active";
            this.ColActive.FieldName = "Active";
            this.ColActive.Name = "ColActive";
            this.ColActive.Visible = true;
            this.ColActive.VisibleIndex = 7;
            this.ColActive.Width = 50;
            //
            // ColMachines
            //
            this.ColMachines.Caption = "Machines";
            this.ColMachines.FieldName = "Machines";
            this.ColMachines.Name = "ColMachines";
            this.ColMachines.Visible = true;
            this.ColMachines.VisibleIndex = 8;
            this.ColMachines.Width = 65;
            //
            // ColContracts
            //
            this.ColContracts.Caption = "Contracts";
            this.ColContracts.FieldName = "Contracts";
            this.ColContracts.Name = "ColContracts";
            this.ColContracts.Visible = true;
            this.ColContracts.VisibleIndex = 9;
            this.ColContracts.Width = 65;
            //
            // ColMonthly
            //
            this.ColMonthly.Caption = "Monthly Rental";
            this.ColMonthly.DisplayFormat.FormatString = "#,##0.00";
            this.ColMonthly.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColMonthly.FieldName = "MonthlyRental";
            this.ColMonthly.Name = "ColMonthly";
            this.ColMonthly.Visible = true;
            this.ColMonthly.VisibleIndex = 10;
            this.ColMonthly.Width = 95;
            //
            // ColModified
            //
            this.ColModified.Caption = "Changed";
            this.ColModified.FieldName = "Changed";
            this.ColModified.Name = "ColModified";
            this.ColModified.Visible = true;
            this.ColModified.VisibleIndex = 11;
            this.ColModified.Width = 150;
            //
            // RentalConsolLst_Form
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1100, 550);
            this.Controls.Add(this.GridConsol);
            this.Controls.Add(this.PanelTop);
            this.Name = "RentalConsolLst_Form";
            this.Text = "Rental Consolidation";
            ((System.ComponentModel.ISupportInitialize)(this.GridViewConsol)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridConsol)).EndInit();
            this.PanelTop.ResumeLayout(false);
            this.PanelTop.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.PanelControl PanelTop;
        private DevExpress.XtraEditors.SimpleButton BtnNew;
        private DevExpress.XtraEditors.SimpleButton BtnEdit;
        private DevExpress.XtraEditors.SimpleButton BtnDelete;
        private DevExpress.XtraEditors.SimpleButton BtnRefresh;
        private DevExpress.XtraEditors.SimpleButton BtnExit;
        private DevExpress.XtraEditors.LabelControl LblHint;
        private DevExpress.XtraGrid.GridControl GridConsol;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewConsol;
        private DevExpress.XtraGrid.Columns.GridColumn ColCode;
        private DevExpress.XtraGrid.Columns.GridColumn ColName;
        private DevExpress.XtraGrid.Columns.GridColumn ColDebtor;
        private DevExpress.XtraGrid.Columns.GridColumn ColDebtorName;
        private DevExpress.XtraGrid.Columns.GridColumn ColRefNo;
        private DevExpress.XtraGrid.Columns.GridColumn ColBillingDay;
        private DevExpress.XtraGrid.Columns.GridColumn ColLineMode;
        private DevExpress.XtraGrid.Columns.GridColumn ColActive;
        private DevExpress.XtraGrid.Columns.GridColumn ColMachines;
        private DevExpress.XtraGrid.Columns.GridColumn ColContracts;
        private DevExpress.XtraGrid.Columns.GridColumn ColMonthly;
        private DevExpress.XtraGrid.Columns.GridColumn ColModified;
    }
}
