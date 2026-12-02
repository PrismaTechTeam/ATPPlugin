namespace ServiceContractPhotocopier.GeneralSetup.MasterForms
{
    partial class InterBillSetup_Form
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private AutoCount.Controls.PanelHeader PanelHeaderTop;
        private DevExpress.XtraEditors.PanelControl PanelToolbar;
        private DevExpress.XtraEditors.SimpleButton BtnNew;
        private DevExpress.XtraEditors.SimpleButton BtnSave;
        private DevExpress.XtraEditors.SimpleButton BtnDelete;
        private DevExpress.XtraEditors.SimpleButton BtnTest;
        private DevExpress.XtraEditors.SimpleButton BtnRefresh;
        private DevExpress.XtraEditors.SimpleButton BtnExit;
        private DevExpress.XtraGrid.GridControl Grid;
        private DevExpress.XtraGrid.Views.Grid.GridView GridView;
        private DevExpress.XtraGrid.Columns.GridColumn ColAlias;
        private DevExpress.XtraGrid.Columns.GridColumn ColServer;
        private DevExpress.XtraGrid.Columns.GridColumn ColDatabase;
        private DevExpress.XtraGrid.Columns.GridColumn ColCompany;
        private DevExpress.XtraGrid.Columns.GridColumn ColTested;
        private DevExpress.XtraEditors.PanelControl PanelDetail;
        private DevExpress.XtraEditors.LabelControl LblThisBookCaption;
        private DevExpress.XtraEditors.LabelControl LblThisBook;
        private DevExpress.XtraEditors.LabelControl LblAlias;
        private DevExpress.XtraEditors.TextEdit TxtAlias;
        private DevExpress.XtraEditors.LabelControl LblServer;
        private DevExpress.XtraEditors.TextEdit TxtServer;
        private DevExpress.XtraEditors.LabelControl LblDatabase;
        private DevExpress.XtraEditors.ButtonEdit TxtDatabase;
        private DevExpress.XtraEditors.CheckEdit ChkWindowsAuth;
        private DevExpress.XtraEditors.LabelControl LblUser;
        private DevExpress.XtraEditors.TextEdit TxtUser;
        private DevExpress.XtraEditors.LabelControl LblPassword;
        private DevExpress.XtraEditors.TextEdit TxtPassword;
        private DevExpress.XtraEditors.LabelControl LblPasswordNote;
        private DevExpress.XtraEditors.LabelControl LblMargin;
        private DevExpress.XtraEditors.SpinEdit SpnMargin;
        private DevExpress.XtraEditors.LabelControl LblMarginNote;
        private DevExpress.XtraEditors.CheckEdit ChkInactive;
        private DevExpress.XtraEditors.CheckEdit ChkIsHq;
        private DevExpress.XtraEditors.LabelControl LblResultCaption;
        private DevExpress.XtraEditors.MemoEdit MemoResult;
        private DevExpress.XtraEditors.PanelControl PanelFooter;
        private DevExpress.XtraEditors.LabelControl LblApiLight;
        private DevExpress.XtraEditors.LabelControl LblApiStatus;
        private DevExpress.XtraEditors.SimpleButton BtnApiCheck;

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.PanelHeaderTop = new AutoCount.Controls.PanelHeader();
            this.PanelToolbar = new DevExpress.XtraEditors.PanelControl();
            this.BtnNew = new DevExpress.XtraEditors.SimpleButton();
            this.BtnSave = new DevExpress.XtraEditors.SimpleButton();
            this.BtnDelete = new DevExpress.XtraEditors.SimpleButton();
            this.BtnTest = new DevExpress.XtraEditors.SimpleButton();
            this.BtnRefresh = new DevExpress.XtraEditors.SimpleButton();
            this.BtnExit = new DevExpress.XtraEditors.SimpleButton();
            this.Grid = new DevExpress.XtraGrid.GridControl();
            this.GridView = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.ColAlias = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColServer = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColDatabase = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColCompany = new DevExpress.XtraGrid.Columns.GridColumn();
            this.ColTested = new DevExpress.XtraGrid.Columns.GridColumn();
            this.PanelDetail = new DevExpress.XtraEditors.PanelControl();
            this.LblThisBookCaption = new DevExpress.XtraEditors.LabelControl();
            this.LblThisBook = new DevExpress.XtraEditors.LabelControl();
            this.LblAlias = new DevExpress.XtraEditors.LabelControl();
            this.TxtAlias = new DevExpress.XtraEditors.TextEdit();
            this.LblServer = new DevExpress.XtraEditors.LabelControl();
            this.TxtServer = new DevExpress.XtraEditors.TextEdit();
            this.LblDatabase = new DevExpress.XtraEditors.LabelControl();
            this.TxtDatabase = new DevExpress.XtraEditors.ButtonEdit();
            this.ChkWindowsAuth = new DevExpress.XtraEditors.CheckEdit();
            this.LblUser = new DevExpress.XtraEditors.LabelControl();
            this.TxtUser = new DevExpress.XtraEditors.TextEdit();
            this.LblPassword = new DevExpress.XtraEditors.LabelControl();
            this.TxtPassword = new DevExpress.XtraEditors.TextEdit();
            this.LblPasswordNote = new DevExpress.XtraEditors.LabelControl();
            this.LblMargin = new DevExpress.XtraEditors.LabelControl();
            this.SpnMargin = new DevExpress.XtraEditors.SpinEdit();
            this.LblMarginNote = new DevExpress.XtraEditors.LabelControl();
            this.ChkInactive = new DevExpress.XtraEditors.CheckEdit();
            this.ChkIsHq = new DevExpress.XtraEditors.CheckEdit();
            this.LblResultCaption = new DevExpress.XtraEditors.LabelControl();
            this.MemoResult = new DevExpress.XtraEditors.MemoEdit();
            this.PanelFooter = new DevExpress.XtraEditors.PanelControl();
            this.LblApiLight = new DevExpress.XtraEditors.LabelControl();
            this.LblApiStatus = new DevExpress.XtraEditors.LabelControl();
            this.BtnApiCheck = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)(this.PanelToolbar)).BeginInit();
            this.PanelToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.Grid)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridView)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelDetail)).BeginInit();
            this.PanelDetail.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.TxtAlias.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtServer.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtDatabase.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkWindowsAuth.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtUser.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtPassword.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.SpnMargin.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkInactive.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkIsHq.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.MemoResult.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PanelFooter)).BeginInit();
            this.PanelFooter.SuspendLayout();
            this.SuspendLayout();
            //
            // PanelHeaderTop
            //
            this.PanelHeaderTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelHeaderTop.Header = "Inter-Billing Setup";
            this.PanelHeaderTop.Hint = "The other company's account book, as this one reaches it. This book takes contracts, machines and readings FROM it, and bills them to its own customers at its own prices. Nothing is ever written back.";
            this.PanelHeaderTop.Location = new System.Drawing.Point(0, 0);
            this.PanelHeaderTop.Name = "PanelHeaderTop";
            this.PanelHeaderTop.Size = new System.Drawing.Size(1060, 56);
            this.PanelHeaderTop.TabIndex = 0;
            //
            // PanelToolbar
            //
            this.PanelToolbar.Controls.Add(this.BtnNew);
            this.PanelToolbar.Controls.Add(this.BtnSave);
            this.PanelToolbar.Controls.Add(this.BtnDelete);
            this.PanelToolbar.Controls.Add(this.BtnTest);
            this.PanelToolbar.Controls.Add(this.BtnRefresh);
            this.PanelToolbar.Controls.Add(this.BtnExit);
            this.PanelToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            this.PanelToolbar.Location = new System.Drawing.Point(0, 56);
            this.PanelToolbar.Name = "PanelToolbar";
            this.PanelToolbar.Size = new System.Drawing.Size(1060, 62);
            this.PanelToolbar.TabIndex = 1;
            //
            // BtnNew
            //
            this.BtnNew.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnNew.Location = new System.Drawing.Point(8, 6);
            this.BtnNew.Name = "BtnNew";
            this.BtnNew.Size = new System.Drawing.Size(86, 50);
            this.BtnNew.TabIndex = 0;
            this.BtnNew.Text = "New";
            this.BtnNew.Click += new System.EventHandler(this.OnNew);
            //
            // BtnSave
            //
            this.BtnSave.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnSave.Location = new System.Drawing.Point(98, 6);
            this.BtnSave.Name = "BtnSave";
            this.BtnSave.Size = new System.Drawing.Size(86, 50);
            this.BtnSave.TabIndex = 1;
            this.BtnSave.Text = "Save";
            this.BtnSave.Click += new System.EventHandler(this.OnSave);
            //
            // BtnDelete
            //
            this.BtnDelete.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnDelete.Location = new System.Drawing.Point(188, 6);
            this.BtnDelete.Name = "BtnDelete";
            this.BtnDelete.Size = new System.Drawing.Size(86, 50);
            this.BtnDelete.TabIndex = 2;
            this.BtnDelete.Text = "Delete";
            this.BtnDelete.Click += new System.EventHandler(this.OnDelete);
            //
            // BtnTest
            //
            this.BtnTest.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnTest.Location = new System.Drawing.Point(278, 6);
            this.BtnTest.Name = "BtnTest";
            this.BtnTest.Size = new System.Drawing.Size(140, 50);
            this.BtnTest.TabIndex = 3;
            this.BtnTest.Text = "Test connection";
            this.BtnTest.Click += new System.EventHandler(this.OnTest);
            //
            // BtnRefresh
            //
            this.BtnRefresh.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnRefresh.Location = new System.Drawing.Point(422, 6);
            this.BtnRefresh.Name = "BtnRefresh";
            this.BtnRefresh.Size = new System.Drawing.Size(86, 50);
            this.BtnRefresh.TabIndex = 4;
            this.BtnRefresh.Text = "Refresh";
            this.BtnRefresh.Click += new System.EventHandler(this.OnRefresh);
            //
            // BtnExit
            //
            this.BtnExit.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleLeft;
            this.BtnExit.Location = new System.Drawing.Point(512, 6);
            this.BtnExit.Name = "BtnExit";
            this.BtnExit.Size = new System.Drawing.Size(86, 50);
            this.BtnExit.TabIndex = 5;
            this.BtnExit.Text = "Exit";
            this.BtnExit.Click += new System.EventHandler(this.OnExit);
            //
            // Grid
            //
            this.Grid.Dock = System.Windows.Forms.DockStyle.Left;
            this.Grid.Location = new System.Drawing.Point(0, 118);
            this.Grid.MainView = this.GridView;
            this.Grid.Name = "Grid";
            this.Grid.Size = new System.Drawing.Size(430, 502);
            this.Grid.TabIndex = 2;
            this.Grid.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
                this.GridView});
            //
            // GridView
            //
            this.GridView.Columns.AddRange(new DevExpress.XtraGrid.Columns.GridColumn[] {
                this.ColAlias, this.ColServer, this.ColDatabase, this.ColCompany, this.ColTested});
            this.GridView.GridControl = this.Grid;
            this.GridView.Name = "GridView";
            this.GridView.OptionsBehavior.Editable = false;
            this.GridView.OptionsView.ShowGroupPanel = false;
            this.GridView.OptionsView.NewItemRowPosition = DevExpress.XtraGrid.Views.Grid.NewItemRowPosition.None;
            //
            // ColAlias
            //
            this.ColAlias.Caption = "Name";
            this.ColAlias.FieldName = "Alias";
            this.ColAlias.Name = "ColAlias";
            this.ColAlias.Visible = true;
            this.ColAlias.VisibleIndex = 0;
            this.ColAlias.Width = 130;
            //
            // ColServer
            //
            this.ColServer.Caption = "Server";
            this.ColServer.FieldName = "ServerName";
            this.ColServer.Name = "ColServer";
            this.ColServer.Visible = true;
            this.ColServer.VisibleIndex = 1;
            this.ColServer.Width = 110;
            //
            // ColDatabase
            //
            this.ColDatabase.Caption = "Database";
            this.ColDatabase.FieldName = "DatabaseName";
            this.ColDatabase.Name = "ColDatabase";
            this.ColDatabase.Visible = true;
            this.ColDatabase.VisibleIndex = 2;
            this.ColDatabase.Width = 130;
            //
            // ColCompany
            //
            this.ColCompany.Caption = "Company";
            this.ColCompany.FieldName = "RemoteCompany";
            this.ColCompany.Name = "ColCompany";
            this.ColCompany.Visible = true;
            this.ColCompany.VisibleIndex = 3;
            this.ColCompany.Width = 150;
            //
            // ColTested
            //
            this.ColTested.Caption = "Reached";
            this.ColTested.FieldName = "Reached";
            this.ColTested.Name = "ColTested";
            this.ColTested.Visible = true;
            this.ColTested.VisibleIndex = 4;
            this.ColTested.Width = 110;
            //
            // PanelDetail
            //
            this.PanelDetail.Controls.Add(this.LblThisBookCaption);
            this.PanelDetail.Controls.Add(this.LblThisBook);
            this.PanelDetail.Controls.Add(this.LblAlias);
            this.PanelDetail.Controls.Add(this.TxtAlias);
            this.PanelDetail.Controls.Add(this.LblServer);
            this.PanelDetail.Controls.Add(this.TxtServer);
            this.PanelDetail.Controls.Add(this.LblDatabase);
            this.PanelDetail.Controls.Add(this.TxtDatabase);
            this.PanelDetail.Controls.Add(this.ChkWindowsAuth);
            this.PanelDetail.Controls.Add(this.LblUser);
            this.PanelDetail.Controls.Add(this.TxtUser);
            this.PanelDetail.Controls.Add(this.LblPassword);
            this.PanelDetail.Controls.Add(this.TxtPassword);
            this.PanelDetail.Controls.Add(this.LblPasswordNote);
            this.PanelDetail.Controls.Add(this.LblMargin);
            this.PanelDetail.Controls.Add(this.SpnMargin);
            this.PanelDetail.Controls.Add(this.LblMarginNote);
            this.PanelDetail.Controls.Add(this.ChkInactive);
            this.PanelDetail.Controls.Add(this.ChkIsHq);
            this.PanelDetail.Controls.Add(this.LblResultCaption);
            this.PanelDetail.Controls.Add(this.MemoResult);
            this.PanelDetail.Dock = System.Windows.Forms.DockStyle.Fill;
            this.PanelDetail.Location = new System.Drawing.Point(430, 118);
            this.PanelDetail.Name = "PanelDetail";
            this.PanelDetail.Size = new System.Drawing.Size(630, 502);
            this.PanelDetail.TabIndex = 3;
            //
            // LblThisBookCaption
            //
            this.LblThisBookCaption.Location = new System.Drawing.Point(16, 14);
            this.LblThisBookCaption.Name = "LblThisBookCaption";
            this.LblThisBookCaption.Size = new System.Drawing.Size(90, 13);
            this.LblThisBookCaption.TabIndex = 0;
            this.LblThisBookCaption.Text = "You are in";
            //
            // LblThisBook
            //
            this.LblThisBook.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblThisBook.Location = new System.Drawing.Point(16, 32);
            this.LblThisBook.Name = "LblThisBook";
            this.LblThisBook.Size = new System.Drawing.Size(596, 32);
            this.LblThisBook.TabIndex = 1;
            this.LblThisBook.Text = "";
            //
            // LblAlias
            //
            this.LblAlias.Location = new System.Drawing.Point(16, 84);
            this.LblAlias.Name = "LblAlias";
            this.LblAlias.Size = new System.Drawing.Size(130, 13);
            this.LblAlias.TabIndex = 2;
            this.LblAlias.Text = "Name for this connection";
            //
            // TxtAlias
            //
            this.TxtAlias.Location = new System.Drawing.Point(200, 80);
            this.TxtAlias.Name = "TxtAlias";
            this.TxtAlias.Properties.MaxLength = 60;
            this.TxtAlias.Size = new System.Drawing.Size(390, 20);
            this.TxtAlias.TabIndex = 3;
            //
            // LblServer
            //
            this.LblServer.Location = new System.Drawing.Point(16, 116);
            this.LblServer.Name = "LblServer";
            this.LblServer.Size = new System.Drawing.Size(80, 13);
            this.LblServer.TabIndex = 4;
            this.LblServer.Text = "SQL server";
            //
            // TxtServer
            //
            this.TxtServer.Location = new System.Drawing.Point(200, 112);
            this.TxtServer.Name = "TxtServer";
            this.TxtServer.Properties.MaxLength = 200;
            this.TxtServer.Size = new System.Drawing.Size(390, 20);
            this.TxtServer.TabIndex = 5;
            //
            // LblDatabase
            //
            this.LblDatabase.Location = new System.Drawing.Point(16, 148);
            this.LblDatabase.Name = "LblDatabase";
            this.LblDatabase.Size = new System.Drawing.Size(80, 13);
            this.LblDatabase.TabIndex = 6;
            this.LblDatabase.Text = "Database";
            //
            // TxtDatabase
            //
            this.TxtDatabase.Location = new System.Drawing.Point(200, 144);
            this.TxtDatabase.Name = "TxtDatabase";
            this.TxtDatabase.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
                new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Ellipsis)});
            this.TxtDatabase.Properties.MaxLength = 200;
            this.TxtDatabase.ButtonClick += new DevExpress.XtraEditors.Controls.ButtonPressedEventHandler(this.OnPickDatabase);
            this.TxtDatabase.Size = new System.Drawing.Size(390, 20);
            this.TxtDatabase.TabIndex = 7;
            //
            // ChkWindowsAuth
            //
            this.ChkWindowsAuth.Location = new System.Drawing.Point(197, 172);
            this.ChkWindowsAuth.Name = "ChkWindowsAuth";
            this.ChkWindowsAuth.Properties.Caption = "Sign in as the Windows user (no user name or password)";
            this.ChkWindowsAuth.Size = new System.Drawing.Size(390, 20);
            this.ChkWindowsAuth.TabIndex = 8;
            this.ChkWindowsAuth.CheckedChanged += new System.EventHandler(this.OnWindowsAuthChanged);
            //
            // LblUser
            //
            this.LblUser.Location = new System.Drawing.Point(16, 204);
            this.LblUser.Name = "LblUser";
            this.LblUser.Size = new System.Drawing.Size(80, 13);
            this.LblUser.TabIndex = 9;
            this.LblUser.Text = "User name";
            //
            // TxtUser
            //
            this.TxtUser.Location = new System.Drawing.Point(200, 200);
            this.TxtUser.Name = "TxtUser";
            this.TxtUser.Properties.MaxLength = 100;
            this.TxtUser.Size = new System.Drawing.Size(390, 20);
            this.TxtUser.TabIndex = 10;
            //
            // LblPassword
            //
            this.LblPassword.Location = new System.Drawing.Point(16, 236);
            this.LblPassword.Name = "LblPassword";
            this.LblPassword.Size = new System.Drawing.Size(80, 13);
            this.LblPassword.TabIndex = 11;
            this.LblPassword.Text = "Password";
            //
            // TxtPassword
            //
            this.TxtPassword.Location = new System.Drawing.Point(200, 232);
            this.TxtPassword.Name = "TxtPassword";
            this.TxtPassword.Properties.MaxLength = 200;
            this.TxtPassword.Properties.PasswordChar = '*';
            this.TxtPassword.Size = new System.Drawing.Size(390, 20);
            this.TxtPassword.TabIndex = 12;
            //
            // LblPasswordNote
            //
            this.LblPasswordNote.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblPasswordNote.Location = new System.Drawing.Point(200, 256);
            this.LblPasswordNote.Name = "LblPasswordNote";
            this.LblPasswordNote.Size = new System.Drawing.Size(390, 26);
            this.LblPasswordNote.TabIndex = 13;
            this.LblPasswordNote.Text = "Stored encrypted and never shown again. Leave blank to keep the one already stored.";
            //
            // LblMargin
            //
            this.LblMargin.Location = new System.Drawing.Point(16, 292);
            this.LblMargin.Name = "LblMargin";
            this.LblMargin.Size = new System.Drawing.Size(80, 13);
            this.LblMargin.TabIndex = 14;
            this.LblMargin.Text = "Margin %";
            //
            // SpnMargin
            //
            this.SpnMargin.EditValue = new decimal(new int[] { 0, 0, 0, 0 });
            this.SpnMargin.Location = new System.Drawing.Point(200, 288);
            this.SpnMargin.Name = "SpnMargin";
            this.SpnMargin.Properties.DisplayFormat.FormatString = "n2";
            this.SpnMargin.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.SpnMargin.Properties.EditFormat.FormatString = "n2";
            this.SpnMargin.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            this.SpnMargin.Properties.MaxValue = new decimal(new int[] { 100000, 0, 0, 0 });
            this.SpnMargin.Properties.MinValue = new decimal(new int[] { 100000, 0, 0, -2147483648 });
            this.SpnMargin.Size = new System.Drawing.Size(110, 20);
            this.SpnMargin.TabIndex = 15;
            //
            // LblMarginNote
            //
            this.LblMarginNote.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            this.LblMarginNote.Location = new System.Drawing.Point(200, 312);
            this.LblMarginNote.Name = "LblMarginNote";
            this.LblMarginNote.Size = new System.Drawing.Size(390, 26);
            this.LblMarginNote.TabIndex = 16;
            this.LblMarginNote.Text = "Added to their prices when you take a contract. Their 1.30 at 30 becomes 1.69. Every price stays editable afterwards.";
            //
            // ChkInactive
            //
            this.ChkInactive.Location = new System.Drawing.Point(197, 348);
            this.ChkInactive.Name = "ChkInactive";
            this.ChkInactive.Properties.Caption = "Not in use (keep the settings, stop using this book)";
            this.ChkInactive.Size = new System.Drawing.Size(390, 20);
            this.ChkInactive.TabIndex = 14;
            //
            // ChkIsHq
            //
            this.ChkIsHq.Location = new System.Drawing.Point(197, 372);
            this.ChkIsHq.Name = "ChkIsHq";
            this.ChkIsHq.Properties.Appearance.Font = new System.Drawing.Font("Tahoma", 8.25F, System.Drawing.FontStyle.Bold);
            this.ChkIsHq.Properties.Appearance.Options.UseFont = true;
            this.ChkIsHq.Properties.Caption = "HQ - Inter-Billing reads contracts and readings from this book";
            this.ChkIsHq.Size = new System.Drawing.Size(410, 20);
            this.ChkIsHq.TabIndex = 17;
            //
            // LblResultCaption
            //
            this.LblResultCaption.Location = new System.Drawing.Point(16, 404);
            this.LblResultCaption.Name = "LblResultCaption";
            this.LblResultCaption.Size = new System.Drawing.Size(80, 13);
            this.LblResultCaption.TabIndex = 15;
            this.LblResultCaption.Text = "Last test";
            //
            // MemoResult
            //
            this.MemoResult.Location = new System.Drawing.Point(16, 424);
            this.MemoResult.Name = "MemoResult";
            this.MemoResult.Properties.ReadOnly = true;
            this.MemoResult.Size = new System.Drawing.Size(596, 72);
            this.MemoResult.TabIndex = 16;
            //
            // PanelFooter
            //
            this.PanelFooter.Controls.Add(this.LblApiLight);
            this.PanelFooter.Controls.Add(this.LblApiStatus);
            this.PanelFooter.Controls.Add(this.BtnApiCheck);
            this.PanelFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.PanelFooter.Location = new System.Drawing.Point(0, 590);
            this.PanelFooter.Name = "PanelFooter";
            this.PanelFooter.Size = new System.Drawing.Size(1060, 30);
            this.PanelFooter.TabIndex = 20;
            //
            // LblApiLight
            //
            this.LblApiLight.Appearance.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold);
            this.LblApiLight.Appearance.ForeColor = System.Drawing.Color.Gray;
            this.LblApiLight.Appearance.Options.UseFont = true;
            this.LblApiLight.Appearance.Options.UseForeColor = true;
            this.LblApiLight.Location = new System.Drawing.Point(10, 4);
            this.LblApiLight.Name = "LblApiLight";
            this.LblApiLight.Size = new System.Drawing.Size(12, 21);
            this.LblApiLight.TabIndex = 0;
            this.LblApiLight.Text = "●";
            //
            // LblApiStatus
            //
            this.LblApiStatus.Location = new System.Drawing.Point(30, 8);
            this.LblApiStatus.Name = "LblApiStatus";
            this.LblApiStatus.Size = new System.Drawing.Size(120, 13);
            this.LblApiStatus.TabIndex = 1;
            this.LblApiStatus.Text = "ATP API: checking...";
            //
            // BtnApiCheck
            //
            this.BtnApiCheck.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.BtnApiCheck.Location = new System.Drawing.Point(970, 3);
            this.BtnApiCheck.Name = "BtnApiCheck";
            this.BtnApiCheck.Size = new System.Drawing.Size(80, 24);
            this.BtnApiCheck.TabIndex = 2;
            this.BtnApiCheck.Text = "Check now";
            //
            // InterBillSetup_Form
            //
            this.ClientSize = new System.Drawing.Size(1060, 620);
            this.Controls.Add(this.PanelDetail);
            this.Controls.Add(this.Grid);
            this.Controls.Add(this.PanelFooter);
            this.Controls.Add(this.PanelToolbar);
            this.Controls.Add(this.PanelHeaderTop);
            this.Name = "InterBillSetup_Form";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Inter-Billing Setup";
            ((System.ComponentModel.ISupportInitialize)(this.MemoResult.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkInactive.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkIsHq.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.SpnMargin.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtPassword.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtUser.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.ChkWindowsAuth.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtDatabase.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtServer.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.TxtAlias.Properties)).EndInit();
            this.PanelFooter.ResumeLayout(false);
            this.PanelFooter.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PanelFooter)).EndInit();
            this.PanelDetail.ResumeLayout(false);
            this.PanelDetail.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PanelDetail)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.GridView)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.Grid)).EndInit();
            this.PanelToolbar.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.PanelToolbar)).EndInit();
            this.ResumeLayout(false);
        }

        #endregion
    }
}
