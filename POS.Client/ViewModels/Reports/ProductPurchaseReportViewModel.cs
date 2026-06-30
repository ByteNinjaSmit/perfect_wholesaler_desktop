using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Product-wise Purchase summary. Per product: Qty Purchased, Purchase Amount,
/// Avg Rate, #Bills, #Suppliers — scope-aware.
/// </summary>
public partial class ProductPurchaseReportViewModel : ReportListViewModel
{
    private readonly IReportAnalyticsService _reports;

    public ObservableCollection<ProductPurchaseRow> Rows { get; } = new();

    protected override string ModuleKey => AppModules.Purchases;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true; // Product name filter

    public ProductPurchaseReportViewModel(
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
        var rows = await _reports.GetProductPurchaseAsync(BuildQuery());
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ResultTotal = Rows.Sum(r => r.PurchaseAmount);
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }
}
