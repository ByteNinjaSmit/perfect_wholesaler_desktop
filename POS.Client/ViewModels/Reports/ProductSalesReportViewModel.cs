using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Product-wise Sales summary. Per product: Qty Sold, Sales Amount, Cost, Profit,
/// Avg Selling Price, Avg Margin % — scope-aware, net of GST and returns.
/// </summary>
public partial class ProductSalesReportViewModel : ReportListViewModel
{
    private readonly IReportAnalyticsService _reports;

    public ObservableCollection<ProductSalesRow> Rows { get; } = new();

    protected override string ModuleKey => AppModules.Sales;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true; // Product name filter

    public ProductSalesReportViewModel(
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
        var rows = await _reports.GetProductSalesAsync(BuildQuery());
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ResultTotal = Rows.Sum(r => r.Profit);
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }
}
