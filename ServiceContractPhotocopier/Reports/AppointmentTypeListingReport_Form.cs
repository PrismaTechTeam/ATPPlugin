using AutoCount.Authentication;
using AutoCount.Data;
using ServiceContractPhotocopier.Classes.BaseForms;

namespace ServiceContractPhotocopier.Reports
{
    // 16/12/2026 user: hide every "coming soon" (IN MAINTENANCE) menu item - "Appointment Type Listing Report (IN MAINTENANCE)" hidden; the form stays.
    [AutoCount.Application.SingleInstanceThreadForm(System.Windows.Forms.FormWindowState.Maximized, true)]
    public partial class AppointmentTypeListingReport_Form : ScpPlaceholder_Form
    {
        protected override string FormCaption { get { return "Appointment Type Listing Report"; } }
        public AppointmentTypeListingReport_Form() { InitializeComponent(); }
        public AppointmentTypeListingReport_Form(UserSession userSession) : base(userSession) { InitializeComponent(); }
        public AppointmentTypeListingReport_Form(DBSetting dbSetting) : base(dbSetting) { InitializeComponent(); }
    }
}
