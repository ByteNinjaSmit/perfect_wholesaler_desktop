using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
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
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _reports = reports;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<ProductPurchaseRow>()
        .Text("Product", r => r.Name)
        .Decimal("Qty Purchased", r => r.QtyPurchased, ExportTotal.Sum)
        .Currency("Purchase Amount", r => r.PurchaseAmount, ExportTotal.Sum)
        .Currency("Avg Rate", r => r.AvgRate)
        .Integer("Bills", r => r.BillCount)
        .Integer("Suppliers", r => r.SupplierCount)
        .Build();

    public override string ExportTitle => "Product-wise Purchase Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var rows = await _reports.GetProductPurchaseAsync(query);
        return new ExportPage(rows.Cast<object>().ToList(), rows.Count);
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
