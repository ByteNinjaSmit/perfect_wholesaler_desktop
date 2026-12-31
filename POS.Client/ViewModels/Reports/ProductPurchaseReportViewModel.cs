using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>Total row under the product-wise purchase grid.</summary>
public sealed record ProductPurchaseTotals(string Qty = "", string Amount = "", string Rate = "");

/// <summary>
/// Product-wise Purchase summary. Per product: Qty Purchased, Purchase Amount,
/// Avg Rate, #Bills, #Suppliers — scope-aware. Stock brought in as Opening Stock can be shown instead of, or with,
/// the purchase bills.
/// </summary>
public partial class ProductPurchaseReportViewModel : ProductReportViewModel<ProductPurchaseRow>
{
    private readonly IReportAnalyticsService _reports;
    private string _source = ProductPurchaseSources.Purchase;

    [ObservableProperty] private ProductPurchaseTotals _totals = new();

    /// <summary>False with an older server, which only knows purchase bills.</summary>
    [ObservableProperty] private bool _hasSourceSwitch;
    [ObservableProperty] private bool _showSourceColumn;
    /// <summary>Opening stock has no bills and no suppliers: their columns are left out.</summary>
    [ObservableProperty] private bool _showBillColumns = true;
    /// <summary>Set when there are no bills in the period but stock was entered as Opening Stock.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasOpeningHint))] private string _openingHint = string.Empty;
    [ObservableProperty] private string _summaryNote = string.Empty;

    public bool HasOpeningHint => OpeningHint.Length > 0;

    public ObservableCollection<ChoiceChip> Sources { get; } = new()
    {
        new(ProductPurchaseSources.Purchase, "Purchases") { IsActive = true },
        new(ProductPurchaseSources.Opening, "Opening stock"),
        new(ProductPurchaseSources.All, "Both"),
    };

    protected override string ModuleKey => AppModules.Purchases;
    protected override bool IsSalesReport => false;

    public ProductPurchaseReportViewModel(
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

    [RelayCommand]
    private Task SelectSourceAsync(string? source)
    {
        _source = source ?? ProductPurchaseSources.Purchase;
        foreach (var chip in Sources) chip.IsActive = chip.Value == _source;
        return ApplyFiltersAsync();
    }

    protected override void ResetExtraFilters()
    {
        _source = ProductPurchaseSources.Purchase;
        foreach (var chip in Sources) chip.IsActive = chip.Value == _source;
    }

    protected override ReportQuery ListQuery()
    {
        var query = base.ListQuery();
        // Unset for plain purchases: that is the server's default, old and new.
        if (_source != ProductPurchaseSources.Purchase) query.Source = _source;
        return query;
    }

    protected override async Task<(List<ProductPurchaseRow> Rows, Action Apply)> FetchRowsAsync(ReportQuery query)
    {
        var rows = _reports.GetProductPurchaseAsync(query);
        ProductPurchaseSummary? summary = null;
        var note = string.Empty;
        try
        {
            var plain = query.Clone();
            plain.Source = null;
            summary = await Products.GetPurchaseSummaryAsync(plain);
        }
        catch (Exception ex) { note = $"Opening stock figures could not be loaded: {ex.Message}"; }

        var list = await rows;
        var source = query.Source ?? ProductPurchaseSources.Purchase;
        return (list, () => ShowSummary(summary, note, source, list.Count));
    }

    private void ShowSummary(ProductPurchaseSummary? summary, string note, string source, int count)
    {
        HasSourceSwitch = summary != null || source != ProductPurchaseSources.Purchase;
        ShowSourceColumn = source == ProductPurchaseSources.All;
        ShowBillColumns = source != ProductPurchaseSources.Opening;
        SummaryNote = note;
        OpeningHint = source == ProductPurchaseSources.Purchase && count == 0 && summary is { OpeningQty: > 0 }
            // Non-breaking spaces keep a figure with its word and its rupee sign.
            ? "No purchase bills in this period.\nYour stock was entered as Opening Stock "
              + $"(qty\u00a0{Figure.Quantity(summary.OpeningQty)}, value\u00a0{SessionMoney.Compact(summary.OpeningAmount).Replace(' ', '\u00a0')})."
            : string.Empty;
    }

    protected override Task LoadAsync()
    {
        OpeningHint = string.Empty;
        return base.LoadAsync();
    }

    protected override Task<ProductDetail> FetchDetailAsync(ProductPurchaseRow row, ReportQuery query) =>
        Products.GetPurchaseDetailAsync(row.ProductId, query);

    protected override void ShowFigures(IReadOnlyList<ProductPurchaseRow> rows)
    {
        var qty = rows.Sum(r => r.QtyPurchased);
        var amount = rows.Sum(r => r.PurchaseAmount);
        var rate = qty > 0 ? Math.Round(amount / qty, 2) : 0;
        ResultTotal = amount;

        var tiles = new List<StatTile>
        {
            new StatTile("Products", rows.Count.ToString("N0", ExportFormatting.Indian)),
            new StatTile("Qty", Figure.Quantity(qty)),
            new StatTile("Amount", SessionMoney.Compact(amount)),
            new StatTile("Average rate", SessionMoney.Compact(rate)),
        };
        // A bill with three products counts three times here, so it is not called "bills".
        if (_source != ProductPurchaseSources.Opening)
            tiles.Add(new StatTile("Bill entries", rows.Sum(r => r.BillCount).ToString("N0", ExportFormatting.Indian))
                { Note = "product lines on bills" });
        Tiles = tiles;
        Totals = new ProductPurchaseTotals(Figure.Quantity(qty), Figure.Money(amount), Figure.Money(rate));
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<ProductPurchaseRow>()
        .Text("Code", r => r.Code)
        .Text("Product", r => r.Name)
        .Text("Barcode", r => r.Barcode)
        .Currency("MRP", r => r.Mrp)
        .Decimal("Qty Purchased", r => r.QtyPurchased, ExportTotal.Sum)
        .Currency("Purchase Amount", r => r.PurchaseAmount, ExportTotal.Sum)
        .Currency("Avg Rate", r => r.AvgRate)
        .Integer("Bills", r => r.BillCount)
        .Integer("Suppliers", r => r.SupplierCount)
        .Text("Source", r => r.SourceText)
        .Percent("Share", r => r.SharePct)
        .Build();

    public override string ExportTitle => "Product-wise Purchase Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
}
