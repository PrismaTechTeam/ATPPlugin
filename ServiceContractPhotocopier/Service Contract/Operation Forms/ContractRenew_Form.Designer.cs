namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    partial class ContractRenew_Form
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        private DevExpress.XtraEditors.GroupControl PanelTop;
        private DevExpress.XtraEditors.LabelControl LblContract;
        private DevExpress.XtraEditors.LabelControl LblWhy;
        private DevExpress.XtraEditors.GroupControl GrpLines;
        private DevExpress.XtraGrid.GridControl GridLines;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewLines;
        private DevExpress.XtraGrid.Columns.GridColumn ColTick;
        private DevExpress.XtraGrid.Columns.GridColumn ColMachine;
        private DevExpress.XtraGrid.Columns.GridColumn ColSerial;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldType;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldPrice;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldN;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldStart;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldEnd;
        private DevExpress.XtraGrid.Columns.GridColumn ColPaidUpTo;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewType;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewPrice;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewN;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewStart;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewEnd;
        private DevExpress.XtraGrid.Columns.GridColumn ColMachineExpiry;
        private DevExpress.XtraGrid.Columns.GridColumn ColNote;
        private DevExpress.XtraEditors.Repository.RepositoryItemCheckEdit RepoTick;
        private DevExpress.XtraEditors.Repository.RepositoryItemSearchLookUpEdit RepoNewType;
        private DevExpress.XtraGrid.Views.Grid.GridView RepoNewTypeView;
        private DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit RepoPrice;
        private DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit RepoMonths;
        private DevExpress.XtraEditors.Repository.RepositoryItemDateEdit RepoStart;
        private DevExpress.XtraEditors.GroupControl PanelTerms;
        private DevExpress.XtraEditors.LabelControl LblExpiry;
        private DevExpress.XtraEditors.DateEdit DtExpiry;
        private DevExpress.XtraEditors.SimpleButton BtnDefaultExpiry;
        private DevExpress.XtraEditors.LabelControl LblRefNo;
        private DevExpress.XtraEditors.TextEdit TxtRefNo;
        private DevExpress.XtraEditors.LabelControl LblRemark;
        private DevExpress.XtraEditors.MemoEdit MemoRemark;
        private DevExpress.XtraEditors.LabelControl LblPreviewMonth;
        private DevExpress.XtraEditors.ComboBoxEdit CboPreviewMonth;
        private DevExpress.XtraEditors.SimpleButton BtnCheck;
        private DevExpress.XtraEditors.GroupControl GrpPreview;
        private DevExpress.XtraEditors.MemoEdit MemoPreview;
        private DevExpress.XtraEditors.GroupControl GrpHistory;
        private DevExpress.XtraGrid.GridControl GridHistory;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewHistory;
        private DevExpress.XtraEditors.PanelControl PanelBottom;
        private DevExpress.XtraEditors.LabelControl LblBottomHint;
        private DevExpress.XtraEditors.SimpleButton BtnRenew;
        private DevExpress.XtraEditors.SimpleButton BtnClose;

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
            this.PanelTop = new DevExpress.XtraEditors.GroupControl();
            this.LblContract = new DevExpress.XtraEditors.LabelControl();
            this.LblWhy = new DevExpress.XtraEditors.LabelControl();
            this.GrpLines = new DevExpress.XtraEditors.GroupControl();
            this.GridLines = new DevExpress.XtraGrid.GridControl();
            this.GridViewLines = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.ColTick = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColMachine = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColSerial = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldType = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldPrice = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldN = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldStart = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldEnd = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColPaidUpTo = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewType = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewPrice = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewN = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewStart = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewEnd = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColMachineExpiry = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNote = new DevExpress.XtraGrid.Columns.GridColumn();
            this.RepoTick = new DevExpress.XtraEditors.Repository.RepositoryItemCheckEdit();
            this.RepoNewType = new DevExpress.XtraEditors.Repository.RepositoryItemSearchLookUpEdit();
            this.RepoNewTypeView = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.RepoPrice = new DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit();
            this.RepoMonths = new DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit();
            this.RepoStart = new DevExpress.XtraEditors.Repository.RepositoryItemDateEdit();
            this.PanelTerms = new DevExpress.XtraEditors.GroupControl();
            this.LblExpiry = new DevExpress.XtraEditors.LabelControl();
            this.DtExpiry = new DevExpress.XtraEditors.DateEdit();
            this.BtnDefaultExpiry = new DevExpress.XtraEditors.SimpleButton();
            this.LblRefNo = new DevExpress.XtraEditors.LabelControl();
            this.TxtRefNo = new DevExpress.XtraEditors.TextEdit();
            this.LblRemark = new DevExpress.XtraEditors.LabelControl();
            this.MemoRemark = new DevExpress.XtraEditors.MemoEdit();
            this.LblPreviewMonth = new DevExpress.XtraEditors.LabelControl();
            this.CboPreviewMonth = new DevExpress.XtraEditors.ComboBoxEdit();
            this.BtnCheck = new DevExpress.XtraEditors.SimpleButton();
            this.GrpPreview = new DevExpress.XtraEditors.GroupControl();
            this.MemoPreview = new DevExpress.XtraEditors.MemoEdit();
            this.GrpHistory = new DevExpress.XtraEditors.GroupControl();
            this.GridHistory = new DevExpress.XtraGrid.GridControl();
            this.GridViewHistory = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.PanelBottom = new DevExpress.XtraEditors.PanelControl();
            this.LblBottomHint = new DevExpress.XtraEditors.LabelControl();
            this.BtnRenew = new DevExpress.XtraEditors.SimpleButton();
            this.BtnClose = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).BeginInit();
            this.PanelTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GrpLines)).BeginInit();
            this.GrpLines.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridLines)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewLines)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoTick)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoNewType)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoNewTypeView)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoPrice)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoMonths)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoStart)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoStart.CalendarTimeProperties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTerms)).BeginInit();
            this.PanelTerms.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.DtExpiry.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.DtExpiry.Properties.CalendarTimeProperties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtRefNo.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MemoRemark.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.CboPreviewMonth.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpPreview)).BeginInit();
            this.GrpPreview.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.MemoPreview.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpHistory)).BeginInit();
            this.GrpHistory.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridHistory)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewHistory)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).BeginInit();
            this.PanelBottom.SuspendLayout();
            this.SuspendLayout();
            //
            // PanelTop
            //
            this.PanelTop.Controls.Add(this.LblContract);
            this.PanelTop.Controls.Add(this.LblWhy);
            this.PanelTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelTop.Location = new System.Drawing.Point(0, 0);
            this.PanelTop.Name = "PanelTop";
            this.PanelTop.Size = new System.Drawing.Size(1180, 86);
            this.PanelTop.TabIndex = 0;
            this.PanelTop.Text = "Renew the same contract -- the old terms are kept on record";
            //
            // LblContract
            //
            this.LblContract.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblContract.Location = new System.Drawing.Point(12, 28);
            this.LblContract.Name = "LblContract";
            this.LblContract.Size = new System.Drawing.Size(1150, 30);
            this.LblContract.TabIndex = 0;
            this.LblContract.Text = "Contract";
            //
            // LblWhy
            //
            this.LblWhy.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblWhy.Location = new System.Drawing.Point(12, 62);
            this.LblWhy.Name = "LblWhy";
            this.LblWhy.Size = new System.Drawing.Size(1150, 16);
            this.LblWhy.TabIndex = 1;
            this.LblWhy.Text = "Why";
            //
            // GrpLines
            //
            this.GrpLines.Controls.Add(this.GridLines);
            this.GrpLines.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GrpLines.Location = new System.Drawing.Point(0, 86);
            this.GrpLines.Name = "GrpLines";
            this.GrpLines.Size = new System.Drawing.Size(1180, 230);
            this.GrpLines.TabIndex = 1;
            this.GrpLines.Text = "New rental terms -- one row per rental meter; tick the machines to renew";
            //
            // GridLines
            //
            this.GridLines.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridLines.Location = new System.Drawing.Point(2, 23);
            this.GridLines.MainView = this.GridViewLines;
            this.GridLines.Name = "GridLines";
            this.GridLines.RepositoryItems.AddRange(new DevExpress.XtraEditors.Repository.RepositoryItem[] {
            this.RepoTick,
            this.RepoNewType,
            this.RepoPrice,
            this.RepoMonths,
            this.RepoStart});
            this.GridLines.Size = new System.Drawing.Size(1176, 205);
            this.GridLines.TabIndex = 0;
            this.GridLines.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewLines});
            //
            // GridViewLines
            //
            this.GridViewLines.Columns.AddRange(new DevExpress.XtraGrid.Columns.GridColumn[] {
            this.ColTick,
            this.ColMachine,
            this.ColSerial,
            this.ColOldType,
            this.ColOldPrice,
            this.ColOldN,
            this.ColOldStart,
            this.ColOldEnd,
            this.ColPaidUpTo,
            this.ColNewType,
            this.ColNewPrice,
            this.ColNewN,
            this.ColNewStart,
            this.ColNewEnd,
            this.ColMachineExpiry,
            this.ColNote});
            this.GridViewLines.GridControl = this.GridLines;
            this.GridViewLines.Name = "GridViewLines";
            this.GridViewLines.OptionsCustomization.AllowGroup = false;
            this.GridViewLines.OptionsView.ColumnAutoWidth = false;
            this.GridViewLines.OptionsView.ShowGroupPanel = false;
            this.GridViewLines.OptionsView.ShowIndicator = false;
            //
            // ColTick
            //
            this.ColTick.Caption = "Renew";
            this.ColTick.ColumnEdit = this.RepoTick;
            this.ColTick.FieldName = "Tick";
            this.ColTick.Name = "ColTick";
            this.ColTick.Visible = true;
            this.ColTick.VisibleIndex = 0;
            this.ColTick.Width = 50;
            //
            // ColMachine
            //
            this.ColMachine.Caption = "Machine";
            this.ColMachine.FieldName = "Machine";
            this.ColMachine.Name = "ColMachine";
            this.ColMachine.OptionsColumn.AllowEdit = false;
            this.ColMachine.Visible = true;
            this.ColMachine.VisibleIndex = 1;
            this.ColMachine.Width = 105;
            //
            // ColSerial
            //
            this.ColSerial.Caption = "Serial";
            this.ColSerial.FieldName = "Serial";
            this.ColSerial.Name = "ColSerial";
            this.ColSerial.OptionsColumn.AllowEdit = false;
            this.ColSerial.Visible = true;
            this.ColSerial.VisibleIndex = 2;
            this.ColSerial.Width = 85;
            //
            // ColOldType
            //
            this.ColOldType.Caption = "Now: Meter";
            this.ColOldType.FieldName = "OldType";
            this.ColOldType.Name = "ColOldType";
            this.ColOldType.OptionsColumn.AllowEdit = false;
            this.ColOldType.Visible = true;
            this.ColOldType.VisibleIndex = 3;
            this.ColOldType.Width = 70;
            //
            // ColOldPrice
            //
            this.ColOldPrice.Caption = "Now: Price";
            this.ColOldPrice.DisplayFormat.FormatString = "#,##0.00##";
            this.ColOldPrice.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColOldPrice.FieldName = "OldPrice";
            this.ColOldPrice.Name = "ColOldPrice";
            this.ColOldPrice.OptionsColumn.AllowEdit = false;
            this.ColOldPrice.Visible = true;
            this.ColOldPrice.VisibleIndex = 4;
            this.ColOldPrice.Width = 70;
            //
            // ColOldN
            //
            this.ColOldN.Caption = "Now: N";
            this.ColOldN.FieldName = "OldN";
            this.ColOldN.Name = "ColOldN";
            this.ColOldN.OptionsColumn.AllowEdit = false;
            this.ColOldN.Visible = true;
            this.ColOldN.VisibleIndex = 5;
            this.ColOldN.Width = 50;
            //
            // ColOldStart
            //
            this.ColOldStart.Caption = "Now: Start";
            this.ColOldStart.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColOldStart.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColOldStart.FieldName = "OldStart";
            this.ColOldStart.Name = "ColOldStart";
            this.ColOldStart.OptionsColumn.AllowEdit = false;
            this.ColOldStart.Visible = true;
            this.ColOldStart.VisibleIndex = 6;
            this.ColOldStart.Width = 75;
            //
            // ColOldEnd
            //
            this.ColOldEnd.Caption = "Now: Ends";
            this.ColOldEnd.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColOldEnd.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColOldEnd.FieldName = "OldEnd";
            this.ColOldEnd.Name = "ColOldEnd";
            this.ColOldEnd.OptionsColumn.AllowEdit = false;
            this.ColOldEnd.Visible = true;
            this.ColOldEnd.VisibleIndex = 7;
            this.ColOldEnd.Width = 75;
            //
            // ColPaidUpTo
            //
            this.ColPaidUpTo.Caption = "Billed Up To";
            this.ColPaidUpTo.FieldName = "PaidUpTo";
            this.ColPaidUpTo.Name = "ColPaidUpTo";
            this.ColPaidUpTo.OptionsColumn.AllowEdit = false;
            this.ColPaidUpTo.Visible = true;
            this.ColPaidUpTo.VisibleIndex = 8;
            this.ColPaidUpTo.Width = 150;
            //
            // ColNewType
            //
            this.ColNewType.Caption = "New: Meter *";
            this.ColNewType.ColumnEdit = this.RepoNewType;
            this.ColNewType.FieldName = "NewType";
            this.ColNewType.Name = "ColNewType";
            this.ColNewType.Visible = true;
            this.ColNewType.VisibleIndex = 9;
            this.ColNewType.Width = 85;
            //
            // ColNewPrice
            //
            this.ColNewPrice.Caption = "New: Price *";
            this.ColNewPrice.ColumnEdit = this.RepoPrice;
            this.ColNewPrice.DisplayFormat.FormatString = "#,##0.00##";
            this.ColNewPrice.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColNewPrice.FieldName = "NewPrice";
            this.ColNewPrice.Name = "ColNewPrice";
            this.ColNewPrice.Visible = true;
            this.ColNewPrice.VisibleIndex = 10;
            this.ColNewPrice.Width = 75;
            //
            // ColNewN
            //
            this.ColNewN.Caption = "New: N *";
            this.ColNewN.ColumnEdit = this.RepoMonths;
            this.ColNewN.FieldName = "NewN";
            this.ColNewN.Name = "ColNewN";
            this.ColNewN.Visible = true;
            this.ColNewN.VisibleIndex = 11;
            this.ColNewN.Width = 55;
            //
            // ColNewStart
            //
            this.ColNewStart.Caption = "New: Start *";
            this.ColNewStart.ColumnEdit = this.RepoStart;
            this.ColNewStart.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColNewStart.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColNewStart.FieldName = "NewStart";
            this.ColNewStart.Name = "ColNewStart";
            this.ColNewStart.Visible = true;
            this.ColNewStart.VisibleIndex = 12;
            this.ColNewStart.Width = 85;
            //
            // ColNewEnd
            //
            this.ColNewEnd.Caption = "New: Ends";
            this.ColNewEnd.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColNewEnd.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColNewEnd.FieldName = "NewEnd";
            this.ColNewEnd.Name = "ColNewEnd";
            this.ColNewEnd.OptionsColumn.AllowEdit = false;
            this.ColNewEnd.Visible = true;
            this.ColNewEnd.VisibleIndex = 13;
            this.ColNewEnd.Width = 75;
            //
            // ColMachineExpiry
            //
            this.ColMachineExpiry.Caption = "Machine Expiry After";
            this.ColMachineExpiry.FieldName = "MachineExpiry";
            this.ColMachineExpiry.Name = "ColMachineExpiry";
            this.ColMachineExpiry.OptionsColumn.AllowEdit = false;
            this.ColMachineExpiry.Visible = true;
            this.ColMachineExpiry.VisibleIndex = 14;
            this.ColMachineExpiry.Width = 120;
            //
            // ColNote
            //
            this.ColNote.Caption = "Note";
            this.ColNote.FieldName = "Note";
            this.ColNote.Name = "ColNote";
            this.ColNote.OptionsColumn.AllowEdit = false;
            this.ColNote.Visible = true;
            this.ColNote.VisibleIndex = 15;
            this.ColNote.Width = 160;
            //
            // RepoTick
            //
            this.RepoTick.AutoHeight = false;
            this.RepoTick.Name = "RepoTick";
            //
            // RepoNewType
            //
            this.RepoNewType.AutoHeight = false;
            this.RepoNewType.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoNewType.DisplayMember = "MeterTypeCode";
            this.RepoNewType.Name = "RepoNewType";
            this.RepoNewType.NullText = "";
            this.RepoNewType.PopupView = this.RepoNewTypeView;
            this.RepoNewType.ValueMember = "MeterTypeCode";
            //
            // RepoNewTypeView
            //
            this.RepoNewTypeView.FocusRectStyle = DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;
            this.RepoNewTypeView.Name = "RepoNewTypeView";
            this.RepoNewTypeView.OptionsSelection.EnableAppearanceFocusedCell = false;
            this.RepoNewTypeView.OptionsView.ShowAutoFilterRow = true;
            this.RepoNewTypeView.OptionsView.ShowGroupPanel = false;
            //
            // RepoPrice
            //
            this.RepoPrice.AutoHeight = false;
            this.RepoPrice.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoPrice.Increment = new decimal(new int[] {
            1,
            0,
            0,
            0});
            this.RepoPrice.MaxValue = new decimal(new int[] {
            9999999,
            0,
            0,
            0});
            this.RepoPrice.Name = "RepoPrice";
            //
            // RepoMonths
            //
            this.RepoMonths.AutoHeight = false;
            this.RepoMonths.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoMonths.IsFloatValue = false;
            this.RepoMonths.MaxValue = new decimal(new int[] {
            600,
            0,
            0,
            0});
            this.RepoMonths.MinValue = new decimal(new int[] {
            1,
            0,
            0,
            0});
            this.RepoMonths.Name = "RepoMonths";
            //
            // RepoStart
            //
            this.RepoStart.AutoHeight = false;
            this.RepoStart.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoStart.CalendarTimeProperties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoStart.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.RepoStart.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.RepoStart.EditFormat.FormatString = "dd/MM/yyyy";
            this.RepoStart.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.RepoStart.Name = "RepoStart";
            //
            // PanelTerms
            //
            this.PanelTerms.Controls.Add(this.LblExpiry);
            this.PanelTerms.Controls.Add(this.DtExpiry);
            this.PanelTerms.Controls.Add(this.BtnDefaultExpiry);
            this.PanelTerms.Controls.Add(this.LblRefNo);
            this.PanelTerms.Controls.Add(this.TxtRefNo);
            this.PanelTerms.Controls.Add(this.LblRemark);
            this.PanelTerms.Controls.Add(this.MemoRemark);
            this.PanelTerms.Controls.Add(this.LblPreviewMonth);
            this.PanelTerms.Controls.Add(this.CboPreviewMonth);
            this.PanelTerms.Controls.Add(this.BtnCheck);
            this.PanelTerms.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelTerms.Location = new System.Drawing.Point(0, 316);
            this.PanelTerms.Name = "PanelTerms";
            this.PanelTerms.Size = new System.Drawing.Size(1180, 100);
            this.PanelTerms.TabIndex = 2;
            this.PanelTerms.Text = "New contract terms";
            //
            // LblExpiry
            //
            this.LblExpiry.Location = new System.Drawing.Point(12, 33);
            this.LblExpiry.Name = "LblExpiry";
            this.LblExpiry.Size = new System.Drawing.Size(105, 13);
            this.LblExpiry.TabIndex = 0;
            this.LblExpiry.Text = "New contract expiry: *";
            //
            // DtExpiry
            //
            this.DtExpiry.EditValue = null;
            this.DtExpiry.Location = new System.Drawing.Point(130, 30);
            this.DtExpiry.Name = "DtExpiry";
            this.DtExpiry.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.DtExpiry.Properties.CalendarTimeProperties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.DtExpiry.Properties.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.DtExpiry.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.DtExpiry.Properties.EditFormat.FormatString = "dd/MM/yyyy";
            this.DtExpiry.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.DtExpiry.Size = new System.Drawing.Size(110, 20);
            this.DtExpiry.TabIndex = 1;
            //
            // BtnDefaultExpiry
            //
            this.BtnDefaultExpiry.Location = new System.Drawing.Point(246, 29);
            this.BtnDefaultExpiry.Name = "BtnDefaultExpiry";
            this.BtnDefaultExpiry.Size = new System.Drawing.Size(150, 22);
            this.BtnDefaultExpiry.TabIndex = 2;
            this.BtnDefaultExpiry.Text = "= Start + N months - 1 day";
            //
            // LblRefNo
            //
            this.LblRefNo.Location = new System.Drawing.Point(420, 33);
            this.LblRefNo.Name = "LblRefNo";
            this.LblRefNo.Size = new System.Drawing.Size(95, 13);
            this.LblRefNo.TabIndex = 3;
            this.LblRefNo.Text = "New Ref No (optional):";
            //
            // TxtRefNo
            //
            this.TxtRefNo.Location = new System.Drawing.Point(530, 30);
            this.TxtRefNo.Name = "TxtRefNo";
            this.TxtRefNo.Properties.MaxLength = 80;
            this.TxtRefNo.Size = new System.Drawing.Size(200, 20);
            this.TxtRefNo.TabIndex = 4;
            //
            // LblRemark
            //
            this.LblRemark.Location = new System.Drawing.Point(12, 62);
            this.LblRemark.Name = "LblRemark";
            this.LblRemark.Size = new System.Drawing.Size(40, 13);
            this.LblRemark.TabIndex = 5;
            this.LblRemark.Text = "Remark:";
            //
            // MemoRemark
            //
            this.MemoRemark.Location = new System.Drawing.Point(130, 58);
            this.MemoRemark.Name = "MemoRemark";
            this.MemoRemark.Properties.MaxLength = 500;
            this.MemoRemark.Size = new System.Drawing.Size(600, 36);
            this.MemoRemark.TabIndex = 6;
            //
            // LblPreviewMonth
            //
            this.LblPreviewMonth.Location = new System.Drawing.Point(760, 33);
            this.LblPreviewMonth.Name = "LblPreviewMonth";
            this.LblPreviewMonth.Size = new System.Drawing.Size(80, 13);
            this.LblPreviewMonth.TabIndex = 7;
            this.LblPreviewMonth.Text = "Preview invoice:";
            //
            // CboPreviewMonth
            //
            this.CboPreviewMonth.Location = new System.Drawing.Point(850, 30);
            this.CboPreviewMonth.Name = "CboPreviewMonth";
            this.CboPreviewMonth.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.CboPreviewMonth.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            this.CboPreviewMonth.Size = new System.Drawing.Size(110, 20);
            this.CboPreviewMonth.TabIndex = 8;
            //
            // BtnCheck
            //
            this.BtnCheck.Location = new System.Drawing.Point(970, 29);
            this.BtnCheck.Name = "BtnCheck";
            this.BtnCheck.Size = new System.Drawing.Size(190, 22);
            this.BtnCheck.TabIndex = 9;
            this.BtnCheck.Text = "Check && Preview";
            //
            // GrpPreview
            //
            this.GrpPreview.Controls.Add(this.MemoPreview);
            this.GrpPreview.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.GrpPreview.Location = new System.Drawing.Point(0, 416);
            this.GrpPreview.Name = "GrpPreview";
            this.GrpPreview.Size = new System.Drawing.Size(1180, 140);
            this.GrpPreview.TabIndex = 3;
            this.GrpPreview.Text = "What the invoice will print (worked out by the billing code) -- and the checks";
            //
            // MemoPreview
            //
            this.MemoPreview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.MemoPreview.Location = new System.Drawing.Point(2, 23);
            this.MemoPreview.Name = "MemoPreview";
            this.MemoPreview.Properties.ReadOnly = true;
            this.MemoPreview.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.MemoPreview.Size = new System.Drawing.Size(1176, 115);
            this.MemoPreview.TabIndex = 0;
            //
            // GrpHistory
            //
            this.GrpHistory.Controls.Add(this.GridHistory);
            this.GrpHistory.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.GrpHistory.Location = new System.Drawing.Point(0, 556);
            this.GrpHistory.Name = "GrpHistory";
            this.GrpHistory.Size = new System.Drawing.Size(1180, 150);
            this.GrpHistory.TabIndex = 4;
            this.GrpHistory.Text = "Renewal history of this contract (the old terms, kept)";
            //
            // GridHistory
            //
            this.GridHistory.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridHistory.Location = new System.Drawing.Point(2, 23);
            this.GridHistory.MainView = this.GridViewHistory;
            this.GridHistory.Name = "GridHistory";
            this.GridHistory.Size = new System.Drawing.Size(1176, 125);
            this.GridHistory.TabIndex = 0;
            this.GridHistory.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewHistory});
            //
            // GridViewHistory
            //
            this.GridViewHistory.GridControl = this.GridHistory;
            this.GridViewHistory.Name = "GridViewHistory";
            this.GridViewHistory.OptionsBehavior.Editable = false;
            this.GridViewHistory.OptionsView.ColumnAutoWidth = false;
            this.GridViewHistory.OptionsView.ShowGroupPanel = false;
            //
            // PanelBottom
            //
            this.PanelBottom.Controls.Add(this.LblBottomHint);
            this.PanelBottom.Controls.Add(this.BtnRenew);
            this.PanelBottom.Controls.Add(this.BtnClose);
            this.PanelBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelBottom.Location = new System.Drawing.Point(0, 706);
            this.PanelBottom.Name = "PanelBottom";
            this.PanelBottom.Size = new System.Drawing.Size(1180, 44);
            this.PanelBottom.TabIndex = 5;
            //
            // LblBottomHint
            //
            this.LblBottomHint.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblBottomHint.Location = new System.Drawing.Point(12, 14);
            this.LblBottomHint.Name = "LblBottomHint";
            this.LblBottomHint.Size = new System.Drawing.Size(860, 16);
            this.LblBottomHint.TabIndex = 0;
            this.LblBottomHint.Text = "The meter is renewed in place: its invoices, readings and period stamps stay linked. Old invoices are not changed.";
            //
            // BtnRenew
            //
            this.BtnRenew.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnRenew.Location = new System.Drawing.Point(890, 10);
            this.BtnRenew.Name = "BtnRenew";
            this.BtnRenew.Size = new System.Drawing.Size(150, 26);
            this.BtnRenew.TabIndex = 1;
            this.BtnRenew.Text = "Renew";
            //
            // BtnClose
            //
            this.BtnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnClose.Location = new System.Drawing.Point(1050, 10);
            this.BtnClose.Name = "BtnClose";
            this.BtnClose.Size = new System.Drawing.Size(115, 26);
            this.BtnClose.TabIndex = 2;
            this.BtnClose.Text = "Close";
            //
            // ContractRenew_Form
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1180, 750);
            this.Controls.Add(this.GrpLines);
            this.Controls.Add(this.PanelTerms);
            this.Controls.Add(this.GrpPreview);
            this.Controls.Add(this.GrpHistory);
            this.Controls.Add(this.PanelBottom);
            this.Controls.Add(this.PanelTop);
            this.MinimizeBox = false;
            this.Name = "ContractRenew_Form";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Renew Contract";
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).EndInit();
            this.PanelTop.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GrpLines)).EndInit();
            this.GrpLines.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GridLines)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewLines)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoTick)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoNewType)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoNewTypeView)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoPrice)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoMonths)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoStart.CalendarTimeProperties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoStart)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTerms)).EndInit();
            this.PanelTerms.ResumeLayout(false);
            this.PanelTerms.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.DtExpiry.Properties.CalendarTimeProperties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.DtExpiry.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtRefNo.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.MemoRemark.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.CboPreviewMonth.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpPreview)).EndInit();
            this.GrpPreview.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.MemoPreview.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpHistory)).EndInit();
            this.GrpHistory.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GridHistory)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewHistory)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).EndInit();
            this.PanelBottom.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion
    }
}
