using AutoCount.Authentication;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes.BaseForms;

namespace ServiceContractPhotocopier.Reports
{
    // 16/12/2026 user: hide every "coming soon" (IN MAINTENANCE) menu item - "Service Item Grade Listing Report (IN MAINTENANCE)" hidden; the form stays.
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public partial class ServiceItemGradeListingReport_Form : ScpPlaceholder_Form
    {
        protected override string FormCaption { get { return "Service Item Grade Listing Report"; } }
        public ServiceItemGradeListingReport_Form() { InitializeComponent(); }
        public ServiceItemGradeListingReport_Form(UserSession userSession) : base(userSession) { InitializeComponent(); }
        public ServiceItemGradeListingReport_Form(DBSetting dbSetting) : base(dbSetting) { InitializeComponent(); }
    }
}
