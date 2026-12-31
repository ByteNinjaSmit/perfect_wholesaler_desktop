using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>Total row under the product-wise sales grid.</summary>
public sealed record ProductSalesTotals(
    string Qty = "", string Returned = "", string Revenue = "", string Cost = "", string Profit = "",
    string Margin = "", string AvgPrice = "", bool IsLoss = false);

/// <summary>
/// Product-wise Sales summary. Per product: Qty Sold, Sales Amount, Cost, Profit,
/// Avg Selling Price, Avg Margin % and share of sales — scope-aware, net of GST and returns.
/// </summary>
public partial class ProductSalesReportViewModel : ProductReportViewModel<ProductSalesRow>
{
    private readonly IReportAnalyticsService _reports;

    [ObservableProperty] private ProductSalesTotals _totals = new();

    protected override string ModuleKey => AppModules.Sales;
    protected override bool IsSalesReport => true;

    public ProductSalesReportViewModel(
        IReportAnalyticsService reports,
        IProductReportService products,
        ISalesService sales,
        IPurchaseService purchases,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(products, sales, purchases, financialYearService, storeService, auth, permissions, exporter)
    {
        _reports = reports;
    }

    protected override async Task<(List<ProductSalesRow> Rows, Action Apply)> FetchRowsAsync(ReportQuery query) =>
        (await _reports.GetProductSalesAsync(query), () => { });

    protected override Task<ProductDetail> FetchDetailAsync(ProductSalesRow row, ReportQuery query) =>
        Products.GetSalesDetailAsync(row.ProductId, query);

    protected override void ShowFigures(IReadOnlyList<ProductSalesRow> rows)
    {
        var qty = rows.Sum(r => r.QtySold);
        var revenue = rows.Sum(r => r.Revenue);
        var cost = rows.Sum(r => r.Cost);
        var profit = rows.Sum(r => r.Profit);
        var margin = revenue > 0 ? Math.Round(profit / revenue * 100, 2) : 0;
        var loss = profit < 0;
        ResultTotal = profit;

        Tiles = new[]
        {
            new StatTile("Products", rows.Count.ToString("N0", ExportFormatting.Indian)),
            new StatTile("Qty sold", Figure.Quantity(qty)),
            new StatTile("Sales", SessionMoney.Compact(revenue)),
            new StatTile("Cost", SessionMoney.Compact(cost)),
            new StatTile("Profit", SessionMoney.Compact(profit)) { Tone = loss ? TileTone.Bad : TileTone.Good },
            new StatTile("Margin", $"{Figure.Number(margin, 1)}%") { Tone = loss ? TileTone.Bad : TileTone.Plain },
        };
        Totals = new ProductSalesTotals(
            Figure.Quantity(qty),
            rows.Any(r => r.ReturnedQty > 0) ? Figure.Quantity(rows.Sum(r => r.ReturnedQty ?? 0)) : "-",
            Figure.Money(revenue), Figure.Money(cost), Figure.Money(profit), Figure.Number(margin, 1),
            qty > 0 ? Figure.Money(Math.Round(revenue / qty, 2)) : "-", loss);
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<ProductSalesRow>()
        .Text("Code", r => r.Code)
        .Text("Product", r => r.Name)
        .Text("Barcode", r => r.Barcode)
        .Currency("MRP", r => r.Mrp)
        .Decimal("Qty Sold", r => r.QtySold, ExportTotal.Sum)
        .Decimal("Returned", r => r.ReturnedQty, ExportTotal.Sum)
        .Currency("Revenue", r => r.Revenue, ExportTotal.Sum)
        .Currency("Cost", r => r.Cost, ExportTotal.Sum)
        .Currency("Profit", r => r.Profit, ExportTotal.Sum)
        .Currency("Avg Selling Price", r => r.AvgSellingPrice)
        .Percent("Avg Margin", r => r.AvgMarginPct)
        .Integer("Bills", r => r.BillCount)
        .Date("Last sold", r => r.LastSoldAt)
        .Percent("Share", r => r.SharePct)
        .Build();

    public override string ExportTitle => "Product-wise Sales Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
}
