using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Transfer report — flattened warehouse→store transfer lines: Transfer No, Product,
/// Qty, Cost, Status. Filters From/To/Product; scope by destination store.
/// </summary>
public partial class TransferReportViewModel : ReportListViewModel
{
    private readonly IReportAnalyticsService _reports;

    public ObservableCollection<TransferReportRow> Rows { get; } = new();

    protected override string ModuleKey => AppModules.Transfers;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true; // Product name filter

    public TransferReportViewModel(
        IReportAnalyticsService reports,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _reports = reports;
    }

    protected override async Task LoadAsync()
    {
        var rows = await _reports.GetTransfersAsync(BuildQuery());
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ResultTotal = Rows.Sum(r => r.Cost);
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }
}
