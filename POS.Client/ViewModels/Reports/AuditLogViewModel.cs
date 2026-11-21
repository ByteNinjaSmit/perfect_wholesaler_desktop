using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Audit Log screen. Scaffold (WP-D0): becomes a <c>ReportListViewModel</c>
/// with filters, grid and detail pane in WP-D4.
/// </summary>
public partial class AuditLogViewModel : BaseViewModel
{
    private readonly IAuditLogService _service;

    public AuditLogViewModel(IAuditLogService service) => _service = service;
}
