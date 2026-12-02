namespace ServiceContractPhotocopier.ServiceContract.OperationForms
{
    partial class ReplaceMachine_Form
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        private DevExpress.XtraEditors.GroupControl PanelTop;
        private DevExpress.XtraEditors.LabelControl LblContract;
        private DevExpress.XtraEditors.LabelControl LblOld;
        private DevExpress.XtraEditors.GroupControl PanelNew;
        private DevExpress.XtraEditors.LabelControl LblDate;
        private DevExpress.XtraEditors.DateEdit DtReplace;
        private DevExpress.XtraEditors.RadioGroup RdoKind;
        private DevExpress.XtraEditors.LabelControl LblExisting;
        private DevExpress.XtraEditors.SearchLookUpEdit SluExisting;
        private DevExpress.XtraGrid.Views.Grid.GridView SluExistingView;
        private DevExpress.XtraEditors.LabelControl LblNo;
        private DevExpress.XtraEditors.TextEdit TxtNewNo;
        private DevExpress.XtraEditors.LabelControl LblNoHint;
        private DevExpress.XtraEditors.LabelControl LblSerial;
        private DevExpress.XtraEditors.TextEdit TxtSerial;
        private DevExpress.XtraEditors.LabelControl LblItemCode;
        private DevExpress.XtraEditors.SearchLookUpEdit SluItemCode;
        private DevExpress.XtraGrid.Views.Grid.GridView SluItemCodeView;
        private DevExpress.XtraEditors.LabelControl LblDesc;
        private DevExpress.XtraEditors.TextEdit TxtDesc;
        private DevExpress.XtraEditors.LabelControl LblRefNo;
        private DevExpress.XtraEditors.TextEdit TxtRefNo;
        private DevExpress.XtraEditors.GroupControl GrpMeters;
        private DevExpress.XtraGrid.GridControl GridMeters;
        private DevExpress.XtraGrid.Views.Grid.GridView GridViewMeters;
        private DevExpress.XtraGrid.Columns.GridColumn ColMeter;
        private DevExpress.XtraGrid.Columns.GridColumn ColName;
        private DevExpress.XtraGrid.Columns.GridColumn ColRole;
        private DevExpress.XtraGrid.Columns.GridColumn ColPrice;
        private DevExpress.XtraGrid.Columns.GridColumn ColFoc;
        private DevExpress.XtraGrid.Columns.GridColumn ColRebate;
        private DevExpress.XtraGrid.Columns.GridColumn ColLadder;
        private DevExpress.XtraGrid.Columns.GridColumn ColRentalStart;
        private DevExpress.XtraGrid.Columns.GridColumn ColN;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldReading;
        private DevExpress.XtraGrid.Columns.GridColumn ColOldDate;
        private DevExpress.XtraGrid.Columns.GridColumn ColNewReading;
        private DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit RepoReading;
        private DevExpress.XtraEditors.GroupControl PanelRemark;
        private DevExpress.XtraEditors.MemoEdit MemoRemark;
        private DevExpress.XtraEditors.SimpleButton BtnCheck;
        private DevExpress.XtraEditors.GroupControl GrpPreview;
        private DevExpress.XtraEditors.MemoEdit MemoPreview;
        private DevExpress.XtraEditors.PanelControl PanelBottom;
        private DevExpress.XtraEditors.LabelControl LblBottomHint;
        private DevExpress.XtraEditors.SimpleButton BtnReplace;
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
            this.LblOld = new DevExpress.XtraEditors.LabelControl();
            this.PanelNew = new DevExpress.XtraEditors.GroupControl();
            this.LblDate = new DevExpress.XtraEditors.LabelControl();
            this.DtReplace = new DevExpress.XtraEditors.DateEdit();
            this.RdoKind = new DevExpress.XtraEditors.RadioGroup();
            this.LblExisting = new DevExpress.XtraEditors.LabelControl();
            this.SluExisting = new DevExpress.XtraEditors.SearchLookUpEdit();
            this.SluExistingView = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.LblNo = new DevExpress.XtraEditors.LabelControl();
            this.TxtNewNo = new DevExpress.XtraEditors.TextEdit();
            this.LblNoHint = new DevExpress.XtraEditors.LabelControl();
            this.LblSerial = new DevExpress.XtraEditors.LabelControl();
            this.TxtSerial = new DevExpress.XtraEditors.TextEdit();
            this.LblItemCode = new DevExpress.XtraEditors.LabelControl();
            this.SluItemCode = new DevExpress.XtraEditors.SearchLookUpEdit();
            this.SluItemCodeView = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.LblDesc = new DevExpress.XtraEditors.LabelControl();
            this.TxtDesc = new DevExpress.XtraEditors.TextEdit();
            this.LblRefNo = new DevExpress.XtraEditors.LabelControl();
            this.TxtRefNo = new DevExpress.XtraEditors.TextEdit();
            this.GrpMeters = new DevExpress.XtraEditors.GroupControl();
            this.GridMeters = new DevExpress.XtraGrid.GridControl();
            this.GridViewMeters = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.ColMeter = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColName = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColRole = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColPrice = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColFoc = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColRebate = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColLadder = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColRentalStart = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColN = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldReading = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColOldDate = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColNewReading = new DevExpress.XtraGrid.Columns.GridColumn();
            this.RepoReading = new DevExpress.XtraEditors.Repository.RepositoryItemSpinEdit();
            this.PanelRemark = new DevExpress.XtraEditors.GroupControl();
            this.MemoRemark = new DevExpress.XtraEditors.MemoEdit();
            this.BtnCheck = new DevExpress.XtraEditors.SimpleButton();
            this.GrpPreview = new DevExpress.XtraEditors.GroupControl();
            this.MemoPreview = new DevExpress.XtraEditors.MemoEdit();
            this.PanelBottom = new DevExpress.XtraEditors.PanelControl();
            this.LblBottomHint = new DevExpress.XtraEditors.LabelControl();
            this.BtnReplace = new DevExpress.XtraEditors.SimpleButton();
            this.BtnClose = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).BeginInit();
            this.PanelTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PanelNew)).BeginInit();
            this.PanelNew.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.DtReplace.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.DtReplace.Properties.CalendarTimeProperties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RdoKind.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluExisting.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluExistingView)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtNewNo.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtSerial.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluItemCode.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluItemCodeView)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtDesc.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtRefNo.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpMeters)).BeginInit();
            this.GrpMeters.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.GridMeters)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewMeters)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoReading)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelRemark)).BeginInit();
            this.PanelRemark.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.MemoRemark.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpPreview)).BeginInit();
            this.GrpPreview.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.MemoPreview.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).BeginInit();
            this.PanelBottom.SuspendLayout();
            this.SuspendLayout();
            //
            // PanelTop
            //
            this.PanelTop.Controls.Add(this.LblContract);
            this.PanelTop.Controls.Add(this.LblOld);
            this.PanelTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelTop.Location = new System.Drawing.Point(0, 0);
            this.PanelTop.Name = "PanelTop";
            this.PanelTop.Size = new System.Drawing.Size(1100, 78);
            this.PanelTop.TabIndex = 0;
            this.PanelTop.Text = "Replace a machine -- the old one stays in the contract (inactive), the new one takes over its terms";
            //
            // LblContract
            //
            this.LblContract.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblContract.Location = new System.Drawing.Point(12, 28);
            this.LblContract.Name = "LblContract";
            this.LblContract.Size = new System.Drawing.Size(1070, 18);
            this.LblContract.TabIndex = 0;
            this.LblContract.Text = "Contract";
            //
            // LblOld
            //
            this.LblOld.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblOld.Location = new System.Drawing.Point(12, 50);
            this.LblOld.Name = "LblOld";
            this.LblOld.Size = new System.Drawing.Size(1070, 18);
            this.LblOld.TabIndex = 1;
            this.LblOld.Text = "Old machine";
            //
            // PanelNew
            //
            this.PanelNew.Controls.Add(this.LblDate);
            this.PanelNew.Controls.Add(this.DtReplace);
            this.PanelNew.Controls.Add(this.RdoKind);
            this.PanelNew.Controls.Add(this.LblExisting);
            this.PanelNew.Controls.Add(this.SluExisting);
            this.PanelNew.Controls.Add(this.LblNo);
            this.PanelNew.Controls.Add(this.TxtNewNo);
            this.PanelNew.Controls.Add(this.LblNoHint);
            this.PanelNew.Controls.Add(this.LblSerial);
            this.PanelNew.Controls.Add(this.TxtSerial);
            this.PanelNew.Controls.Add(this.LblItemCode);
            this.PanelNew.Controls.Add(this.SluItemCode);
            this.PanelNew.Controls.Add(this.LblDesc);
            this.PanelNew.Controls.Add(this.TxtDesc);
            this.PanelNew.Controls.Add(this.LblRefNo);
            this.PanelNew.Controls.Add(this.TxtRefNo);
            this.PanelNew.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelNew.Location = new System.Drawing.Point(0, 78);
            this.PanelNew.Name = "PanelNew";
            this.PanelNew.Size = new System.Drawing.Size(1100, 122);
            this.PanelNew.TabIndex = 1;
            this.PanelNew.Text = "The replace date and the new machine";
            //
            // LblDate
            //
            this.LblDate.Location = new System.Drawing.Point(12, 32);
            this.LblDate.Name = "LblDate";
            this.LblDate.Size = new System.Drawing.Size(77, 13);
            this.LblDate.TabIndex = 0;
            this.LblDate.Text = "Replace date: *";
            //
            // DtReplace
            //
            this.DtReplace.EditValue = null;
            this.DtReplace.Location = new System.Drawing.Point(110, 29);
            this.DtReplace.Name = "DtReplace";
            this.DtReplace.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.DtReplace.Properties.CalendarTimeProperties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.DtReplace.Properties.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.DtReplace.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.DtReplace.Properties.EditFormat.FormatString = "dd/MM/yyyy";
            this.DtReplace.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.DtReplace.Size = new System.Drawing.Size(110, 20);
            this.DtReplace.TabIndex = 1;
            //
            // RdoKind
            //
            this.RdoKind.Location = new System.Drawing.Point(240, 26);
            this.RdoKind.Name = "RdoKind";
            this.RdoKind.Properties.Columns = 2;
            this.RdoKind.Properties.Items.AddRange(new DevExpress.XtraEditors.Controls.RadioGroupItem[] {
            new DevExpress.XtraEditors.Controls.RadioGroupItem("N", "A new machine"),
            new DevExpress.XtraEditors.Controls.RadioGroupItem("E", "An existing machine with no contract")});
            this.RdoKind.Size = new System.Drawing.Size(400, 25);
            this.RdoKind.TabIndex = 2;
            //
            // LblExisting
            //
            this.LblExisting.Location = new System.Drawing.Point(660, 32);
            this.LblExisting.Name = "LblExisting";
            this.LblExisting.Size = new System.Drawing.Size(88, 13);
            this.LblExisting.TabIndex = 3;
            this.LblExisting.Text = "Existing machine:";
            //
            // SluExisting
            //
            this.SluExisting.Location = new System.Drawing.Point(770, 29);
            this.SluExisting.Name = "SluExisting";
            this.SluExisting.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.SluExisting.Properties.NullText = "";
            this.SluExisting.Properties.PopupView = this.SluExistingView;
            this.SluExisting.Size = new System.Drawing.Size(310, 20);
            this.SluExisting.TabIndex = 4;
            //
            // SluExistingView
            //
            this.SluExistingView.FocusRectStyle = DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;
            this.SluExistingView.Name = "SluExistingView";
            this.SluExistingView.OptionsSelection.EnableAppearanceFocusedCell = false;
            this.SluExistingView.OptionsView.ShowAutoFilterRow = true;
            this.SluExistingView.OptionsView.ShowGroupPanel = false;
            //
            // LblNo
            //
            this.LblNo.Location = new System.Drawing.Point(12, 62);
            this.LblNo.Name = "LblNo";
            this.LblNo.Size = new System.Drawing.Size(65, 13);
            this.LblNo.TabIndex = 5;
            this.LblNo.Text = "New CSSI No:";
            //
            // TxtNewNo
            //
            this.TxtNewNo.Location = new System.Drawing.Point(110, 59);
            this.TxtNewNo.Name = "TxtNewNo";
            this.TxtNewNo.Properties.MaxLength = 50;
            this.TxtNewNo.Size = new System.Drawing.Size(150, 20);
            this.TxtNewNo.TabIndex = 6;
            //
            // LblNoHint
            //
            this.LblNoHint.Location = new System.Drawing.Point(266, 62);
            this.LblNoHint.Name = "LblNoHint";
            this.LblNoHint.Size = new System.Drawing.Size(110, 13);
            this.LblNoHint.TabIndex = 7;
            this.LblNoHint.Text = "(blank = next number)";
            //
            // LblSerial
            //
            this.LblSerial.Location = new System.Drawing.Point(400, 62);
            this.LblSerial.Name = "LblSerial";
            this.LblSerial.Size = new System.Drawing.Size(58, 13);
            this.LblSerial.TabIndex = 8;
            this.LblSerial.Text = "Serial No: *";
            //
            // TxtSerial
            //
            this.TxtSerial.Location = new System.Drawing.Point(480, 59);
            this.TxtSerial.Name = "TxtSerial";
            this.TxtSerial.Properties.MaxLength = 60;
            this.TxtSerial.Size = new System.Drawing.Size(160, 20);
            this.TxtSerial.TabIndex = 9;
            //
            // LblItemCode
            //
            this.LblItemCode.Location = new System.Drawing.Point(660, 62);
            this.LblItemCode.Name = "LblItemCode";
            this.LblItemCode.Size = new System.Drawing.Size(53, 13);
            this.LblItemCode.TabIndex = 10;
            this.LblItemCode.Text = "Item Code:";
            //
            // SluItemCode
            //
            this.SluItemCode.Location = new System.Drawing.Point(770, 59);
            this.SluItemCode.Name = "SluItemCode";
            this.SluItemCode.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.SluItemCode.Properties.NullText = "";
            this.SluItemCode.Properties.PopupView = this.SluItemCodeView;
            this.SluItemCode.Size = new System.Drawing.Size(310, 20);
            this.SluItemCode.TabIndex = 11;
            //
            // SluItemCodeView
            //
            this.SluItemCodeView.FocusRectStyle = DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;
            this.SluItemCodeView.Name = "SluItemCodeView";
            this.SluItemCodeView.OptionsSelection.EnableAppearanceFocusedCell = false;
            this.SluItemCodeView.OptionsView.ShowAutoFilterRow = true;
            this.SluItemCodeView.OptionsView.ShowGroupPanel = false;
            //
            // LblDesc
            //
            this.LblDesc.Location = new System.Drawing.Point(12, 92);
            this.LblDesc.Name = "LblDesc";
            this.LblDesc.Size = new System.Drawing.Size(57, 13);
            this.LblDesc.TabIndex = 12;
            this.LblDesc.Text = "Description:";
            //
            // TxtDesc
            //
            this.TxtDesc.Location = new System.Drawing.Point(110, 89);
            this.TxtDesc.Name = "TxtDesc";
            this.TxtDesc.Properties.MaxLength = 200;
            this.TxtDesc.Size = new System.Drawing.Size(530, 20);
            this.TxtDesc.TabIndex = 13;
            //
            // LblRefNo
            //
            this.LblRefNo.Location = new System.Drawing.Point(660, 92);
            this.LblRefNo.Name = "LblRefNo";
            this.LblRefNo.Size = new System.Drawing.Size(36, 13);
            this.LblRefNo.TabIndex = 14;
            this.LblRefNo.Text = "Ref No:";
            //
            // TxtRefNo
            //
            this.TxtRefNo.Location = new System.Drawing.Point(770, 89);
            this.TxtRefNo.Name = "TxtRefNo";
            this.TxtRefNo.Properties.MaxLength = 80;
            this.TxtRefNo.Size = new System.Drawing.Size(310, 20);
            this.TxtRefNo.TabIndex = 15;
            //
            // GrpMeters
            //
            this.GrpMeters.Controls.Add(this.GridMeters);
            this.GrpMeters.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GrpMeters.Location = new System.Drawing.Point(0, 200);
            this.GrpMeters.Name = "GrpMeters";
            this.GrpMeters.Size = new System.Drawing.Size(1100, 176);
            this.GrpMeters.TabIndex = 2;
            this.GrpMeters.Text = "Carried over from the old machine -- enter the NEW machine's own reading of each counter on the replace date";
            //
            // GridMeters
            //
            this.GridMeters.Dock = System.Windows.Forms.DockStyle.Fill;
            this.GridMeters.Location = new System.Drawing.Point(2, 23);
            this.GridMeters.MainView = this.GridViewMeters;
            this.GridMeters.Name = "GridMeters";
            this.GridMeters.RepositoryItems.AddRange(new DevExpress.XtraEditors.Repository.RepositoryItem[] {
            this.RepoReading});
            this.GridMeters.Size = new System.Drawing.Size(1096, 151);
            this.GridMeters.TabIndex = 0;
            this.GridMeters.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
            this.GridViewMeters});
            //
            // GridViewMeters
            //
            this.GridViewMeters.Columns.AddRange(new DevExpress.XtraGrid.Columns.GridColumn[] {
            this.ColMeter,
            this.ColName,
            this.ColRole,
            this.ColPrice,
            this.ColFoc,
            this.ColRebate,
            this.ColLadder,
            this.ColRentalStart,
            this.ColN,
            this.ColOldReading,
            this.ColOldDate,
            this.ColNewReading});
            this.GridViewMeters.GridControl = this.GridMeters;
            this.GridViewMeters.Name = "GridViewMeters";
            this.GridViewMeters.OptionsCustomization.AllowGroup = false;
            this.GridViewMeters.OptionsView.ColumnAutoWidth = false;
            this.GridViewMeters.OptionsView.ShowGroupPanel = false;
            this.GridViewMeters.OptionsView.ShowIndicator = false;
            //
            // ColMeter
            //
            this.ColMeter.Caption = "Meter";
            this.ColMeter.FieldName = "Meter";
            this.ColMeter.Name = "ColMeter";
            this.ColMeter.OptionsColumn.AllowEdit = false;
            this.ColMeter.Visible = true;
            this.ColMeter.VisibleIndex = 0;
            this.ColMeter.Width = 80;
            //
            // ColName
            //
            this.ColName.Caption = "Name";
            this.ColName.FieldName = "Name";
            this.ColName.Name = "ColName";
            this.ColName.OptionsColumn.AllowEdit = false;
            this.ColName.Visible = true;
            this.ColName.VisibleIndex = 1;
            this.ColName.Width = 170;
            //
            // ColRole
            //
            this.ColRole.Caption = "Role";
            this.ColRole.FieldName = "Role";
            this.ColRole.Name = "ColRole";
            this.ColRole.OptionsColumn.AllowEdit = false;
            this.ColRole.Visible = true;
            this.ColRole.VisibleIndex = 2;
            this.ColRole.Width = 60;
            //
            // ColPrice
            //
            this.ColPrice.Caption = "Rate / Price";
            this.ColPrice.DisplayFormat.FormatString = "#,##0.00####";
            this.ColPrice.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColPrice.FieldName = "Price";
            this.ColPrice.Name = "ColPrice";
            this.ColPrice.OptionsColumn.AllowEdit = false;
            this.ColPrice.Visible = true;
            this.ColPrice.VisibleIndex = 3;
            this.ColPrice.Width = 80;
            //
            // ColFoc
            //
            this.ColFoc.Caption = "FOC";
            this.ColFoc.DisplayFormat.FormatString = "#,##0";
            this.ColFoc.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColFoc.FieldName = "Foc";
            this.ColFoc.Name = "ColFoc";
            this.ColFoc.OptionsColumn.AllowEdit = false;
            this.ColFoc.Visible = true;
            this.ColFoc.VisibleIndex = 4;
            this.ColFoc.Width = 60;
            //
            // ColRebate
            //
            this.ColRebate.Caption = "Rebate %";
            this.ColRebate.FieldName = "Rebate";
            this.ColRebate.Name = "ColRebate";
            this.ColRebate.OptionsColumn.AllowEdit = false;
            this.ColRebate.Visible = true;
            this.ColRebate.VisibleIndex = 5;
            this.ColRebate.Width = 60;
            //
            // ColLadder
            //
            this.ColLadder.Caption = "Ladder / Tiers";
            this.ColLadder.FieldName = "Ladder";
            this.ColLadder.Name = "ColLadder";
            this.ColLadder.OptionsColumn.AllowEdit = false;
            this.ColLadder.Visible = true;
            this.ColLadder.VisibleIndex = 6;
            this.ColLadder.Width = 90;
            //
            // ColRentalStart
            //
            this.ColRentalStart.Caption = "Rental Start";
            this.ColRentalStart.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColRentalStart.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColRentalStart.FieldName = "RentalStart";
            this.ColRentalStart.Name = "ColRentalStart";
            this.ColRentalStart.OptionsColumn.AllowEdit = false;
            this.ColRentalStart.Visible = true;
            this.ColRentalStart.VisibleIndex = 7;
            this.ColRentalStart.Width = 80;
            //
            // ColN
            //
            this.ColN.Caption = "N";
            this.ColN.FieldName = "N";
            this.ColN.Name = "ColN";
            this.ColN.OptionsColumn.AllowEdit = false;
            this.ColN.Visible = true;
            this.ColN.VisibleIndex = 8;
            this.ColN.Width = 40;
            //
            // ColOldReading
            //
            this.ColOldReading.Caption = "Old: Last Reading";
            this.ColOldReading.DisplayFormat.FormatString = "#,##0.##";
            this.ColOldReading.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColOldReading.FieldName = "OldReading";
            this.ColOldReading.Name = "ColOldReading";
            this.ColOldReading.OptionsColumn.AllowEdit = false;
            this.ColOldReading.Visible = true;
            this.ColOldReading.VisibleIndex = 9;
            this.ColOldReading.Width = 100;
            //
            // ColOldDate
            //
            this.ColOldDate.Caption = "Old: Read On";
            this.ColOldDate.DisplayFormat.FormatString = "dd/MM/yyyy";
            this.ColOldDate.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            this.ColOldDate.FieldName = "OldDate";
            this.ColOldDate.Name = "ColOldDate";
            this.ColOldDate.OptionsColumn.AllowEdit = false;
            this.ColOldDate.Visible = true;
            this.ColOldDate.VisibleIndex = 10;
            this.ColOldDate.Width = 80;
            //
            // ColNewReading
            //
            this.ColNewReading.Caption = "New: Initial Reading *";
            this.ColNewReading.ColumnEdit = this.RepoReading;
            this.ColNewReading.DisplayFormat.FormatString = "#,##0.##";
            this.ColNewReading.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.ColNewReading.FieldName = "NewReading";
            this.ColNewReading.Name = "ColNewReading";
            this.ColNewReading.Visible = true;
            this.ColNewReading.VisibleIndex = 11;
            this.ColNewReading.Width = 120;
            //
            // RepoReading
            //
            this.RepoReading.AutoHeight = false;
            this.RepoReading.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
            new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.RepoReading.MaxValue = new decimal(new int[] {
            999999999,
            0,
            0,
            0});
            this.RepoReading.Name = "RepoReading";
            //
            // PanelRemark
            //
            this.PanelRemark.Controls.Add(this.MemoRemark);
            this.PanelRemark.Controls.Add(this.BtnCheck);
            this.PanelRemark.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelRemark.Location = new System.Drawing.Point(0, 376);
            this.PanelRemark.Name = "PanelRemark";
            this.PanelRemark.Size = new System.Drawing.Size(1100, 66);
            this.PanelRemark.TabIndex = 3;
            this.PanelRemark.Text = "Remark (kept in the contract's Change History)";
            //
            // MemoRemark
            //
            this.MemoRemark.Location = new System.Drawing.Point(12, 27);
            this.MemoRemark.Name = "MemoRemark";
            this.MemoRemark.Properties.MaxLength = 500;
            this.MemoRemark.Size = new System.Drawing.Size(860, 32);
            this.MemoRemark.TabIndex = 0;
            //
            // BtnCheck
            //
            this.BtnCheck.Location = new System.Drawing.Point(890, 30);
            this.BtnCheck.Name = "BtnCheck";
            this.BtnCheck.Size = new System.Drawing.Size(190, 24);
            this.BtnCheck.TabIndex = 1;
            this.BtnCheck.Text = "Check && Preview";
            //
            // GrpPreview
            //
            this.GrpPreview.Controls.Add(this.MemoPreview);
            this.GrpPreview.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.GrpPreview.Location = new System.Drawing.Point(0, 442);
            this.GrpPreview.Name = "GrpPreview";
            this.GrpPreview.Size = new System.Drawing.Size(1100, 190);
            this.GrpPreview.TabIndex = 4;
            this.GrpPreview.Text = "What will happen -- and the checks";
            //
            // MemoPreview
            //
            this.MemoPreview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.MemoPreview.Location = new System.Drawing.Point(2, 23);
            this.MemoPreview.Name = "MemoPreview";
            this.MemoPreview.Properties.ReadOnly = true;
            this.MemoPreview.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.MemoPreview.Size = new System.Drawing.Size(1096, 165);
            this.MemoPreview.TabIndex = 0;
            //
            // PanelBottom
            //
            this.PanelBottom.Controls.Add(this.LblBottomHint);
            this.PanelBottom.Controls.Add(this.BtnReplace);
            this.PanelBottom.Controls.Add(this.BtnClose);
            this.PanelBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelBottom.Location = new System.Drawing.Point(0, 632);
            this.PanelBottom.Name = "PanelBottom";
            this.PanelBottom.Size = new System.Drawing.Size(1100, 44);
            this.PanelBottom.TabIndex = 5;
            //
            // LblBottomHint
            //
            this.LblBottomHint.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblBottomHint.Location = new System.Drawing.Point(12, 14);
            this.LblBottomHint.Name = "LblBottomHint";
            this.LblBottomHint.Size = new System.Drawing.Size(800, 16);
            this.LblBottomHint.TabIndex = 0;
            this.LblBottomHint.Text = "The old machine keeps its readings, invoices and Billing History. It bills its last month; the new one from the next month.";
            //
            // BtnReplace
            //
            this.BtnReplace.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnReplace.Location = new System.Drawing.Point(830, 10);
            this.BtnReplace.Name = "BtnReplace";
            this.BtnReplace.Size = new System.Drawing.Size(130, 26);
            this.BtnReplace.TabIndex = 1;
            this.BtnReplace.Text = "Replace";
            //
            // BtnClose
            //
            this.BtnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnClose.Location = new System.Drawing.Point(970, 10);
            this.BtnClose.Name = "BtnClose";
            this.BtnClose.Size = new System.Drawing.Size(115, 26);
            this.BtnClose.TabIndex = 2;
            this.BtnClose.Text = "Close";
            //
            // ReplaceMachine_Form
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1100, 676);
            this.Controls.Add(this.GrpMeters);
            this.Controls.Add(this.PanelRemark);
            this.Controls.Add(this.GrpPreview);
            this.Controls.Add(this.PanelBottom);
            this.Controls.Add(this.PanelNew);
            this.Controls.Add(this.PanelTop);
            this.MinimizeBox = false;
            this.Name = "ReplaceMachine_Form";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Replace Machine";
            ((System.ComponentModel.ISupportInitialize)(this.PanelTop)).EndInit();
            this.PanelTop.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.PanelNew)).EndInit();
            this.PanelNew.ResumeLayout(false);
            this.PanelNew.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.DtReplace.Properties.CalendarTimeProperties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.DtReplace.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RdoKind.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluExistingView)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluExisting.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtNewNo.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtSerial.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluItemCodeView)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SluItemCode.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtDesc.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtRefNo.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpMeters)).EndInit();
            this.GrpMeters.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.GridMeters)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridViewMeters)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.RepoReading)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelRemark)).EndInit();
            this.PanelRemark.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.MemoRemark.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GrpPreview)).EndInit();
            this.GrpPreview.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.MemoPreview.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelBottom)).EndInit();
            this.PanelBottom.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion
    }
}
