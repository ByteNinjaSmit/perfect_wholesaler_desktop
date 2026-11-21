using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>GST Returns screen. Scaffold (WP-D0); implemented in WP-D5.</summary>
public partial class GstReportViewModel : BaseViewModel
{
    private readonly IGstReportService _service;

    public GstReportViewModel(IGstReportService service) => _service = service;
}
