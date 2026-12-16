using AutoCount.Authentication;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes.BaseForms;

namespace ServiceContractPhotocopier.Reports
{
    // 16/12/2026 user: hide every "coming soon" (IN MAINTENANCE) menu item - "Service Solution Listing Report (IN MAINTENANCE)" hidden; the form stays.
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public partial class ServiceSolutionListingReport_Form : ScpPlaceholder_Form
    {
        protected override string FormCaption { get { return "Service Solution Listing Report"; } }
        public ServiceSolutionListingReport_Form() { InitializeComponent(); }
        public ServiceSolutionListingReport_Form(UserSession userSession) : base(userSession) { InitializeComponent(); }
        public ServiceSolutionListingReport_Form(DBSetting dbSetting) : base(dbSetting) { InitializeComponent(); }
    }
}
