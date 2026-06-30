using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Franchise analytics — per franchise store: Sales, Purchase, Outstanding, Profit,
/// Margin. Scope picks all franchise stores (default) or one.
/// </summary>
public partial class FranchiseAnalyticsReportViewModel : ReportListViewModel
{
    private readonly IReportAnalyticsService _reports;

    public ObservableCollection<FranchiseReportRow> Rows { get; } = new();

    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public FranchiseAnalyticsReportViewModel(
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
        var rows = await _reports.GetFranchiseAsync(BuildQuery());
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ResultTotal = Rows.Sum(r => r.Profit);
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }
}
