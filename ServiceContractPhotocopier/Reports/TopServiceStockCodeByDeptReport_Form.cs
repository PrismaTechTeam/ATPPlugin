using AutoCount.Authentication;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes.BaseForms;

namespace ServiceContractPhotocopier.Reports
{
    // 16/12/2026 user: hide every "coming soon" (IN MAINTENANCE) menu item - "Top Service Stock Code by Department Report (IN MAINTENANCE)" hidden; the form stays.
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public partial class TopServiceStockCodeByDeptReport_Form : ScpPlaceholder_Form
    {
        protected override string FormCaption { get { return "Top Service Stock Code by Department Report"; } }
        public TopServiceStockCodeByDeptReport_Form() { InitializeComponent(); }
        public TopServiceStockCodeByDeptReport_Form(UserSession userSession) : base(userSession) { InitializeComponent(); }
        public TopServiceStockCodeByDeptReport_Form(DBSetting dbSetting) : base(dbSetting) { InitializeComponent(); }
    }
}
