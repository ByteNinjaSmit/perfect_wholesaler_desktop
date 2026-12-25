using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Scoped Inventory / Stock Report. Reuses the shared report filter bar (date range +
/// financial year + scope + store + category + stock status) and renders the header as
/// two statistic strips — Quantity Statistics and Value Statistics — plus a per-entity
/// current-stock card strip (Warehouse / each Store) and a per-product drilldown grid.
///
/// Every value figure uses the inventory cost applicable to the scope (warehouse FIFO
/// cost, company-store transfer cost, franchise wholesale cost), consistent with the
/// profit &amp; loss logic. Money figures are net of GST.
///
/// Scope (enforced server-side from the token):
///   • super admin → free scope choice (company / warehouse / stores / franchise).
///   • store-scoped user → locked to their own store.
/// </summary>
public partial class InventoryReportViewModel : ReportListViewModel
{
    private readonly IInventoryReportService _inventory;
    private readonly IProductService _products;
    private bool _categoriesLoaded;

    public ObservableCollection<InventoryStatTile> QtyTiles { get; } = new();
    public ObservableCollection<InventoryStatTile> ValueTiles { get; } = new();
    public ObservableCollection<InventoryScopeCard> Cards { get; } = new();
    public ObservableCollection<InventoryProductRow> ProductRows { get; } = new();

    [ObservableProperty] private bool _hasProducts;
    [ObservableProperty] private bool _hasCards;

    protected override string ModuleKey => AppModules.Inventory;

    /// <summary>Reports ▸ Send on WhatsApp (shared dialog, see ReportListViewModel).</summary>
    public override string? WhatsAppShareReportType => ReportShareConstants.Inventory;

    /// <summary>The inventory search narrows products, so the shared PDF honours it.</summary>
    protected override bool ShareIncludesSearch => true;

    // Inventory report: scope-aware, category + stock-status + search (name/barcode).
    // No bill-type / status / payment — those are transaction-only filters.
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true;
    public override bool ShowCategoryFilter => true;
    public override bool ShowStockStatusFilter => true;

    public InventoryReportViewModel(
        IInventoryReportService inventory,
        IProductService products,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _inventory = inventory;
        _products = products;
    }

    protected override async Task LoadAsync()
    {
        await EnsureCategoriesAsync();

        var query = BuildQuery();
        var summary = await _inventory.GetSummaryAsync(query);
        var products = await _inventory.GetByProductAsync(query);

        BuildTiles(summary);

        Cards.Clear();
        foreach (var c in summary.Cards) Cards.Add(c);
        HasCards = Cards.Count > 0;

        ProductRows.Clear();
        foreach (var p in products) ProductRows.Add(p);
        HasProducts = ProductRows.Count > 0;

        // Footer anchor: current inventory value for the selected scope.
        ResultTotal = summary.Value.CurrentInventoryValue;

        // Summary report — pagination is not used.
        TotalCount = ProductRows.Count;
        TotalPages = 1;
        Page = 1;
    }

    private async Task EnsureCategoriesAsync()
    {
        if (_categoriesLoaded) return;
        _categoriesLoaded = true;
        try
        {
            var cats = await _products.GetCategoriesAsync();
            Categories.Clear();
            Categories.Add(new Category { Id = string.Empty, Name = "All Categories" });
            foreach (var c in cats.OrderBy(c => c.Name)) Categories.Add(c);
            SelectedCategory = Categories.FirstOrDefault();
        }
        catch { /* category combo stays with "All" only */ }
    }

    private void BuildTiles(InventorySummary s)
    {
        var (qty, val) = BuildStatTiles(s);
        QtyTiles.Clear();
        foreach (var t in qty) QtyTiles.Add(t);
        ValueTiles.Clear();
        foreach (var t in val) ValueTiles.Add(t);
    }

    private static (List<InventoryStatTile> Qty, List<InventoryStatTile> Value) BuildStatTiles(InventorySummary s)
    {
        var q = s.Quantity;
        var v = s.Value;

        var qty = new List<InventoryStatTile>
        {
            Qty("Total Products", q.TotalProducts, primary: true),
            Qty("Current Stock", q.CurrentStockQty, primary: true),
            Qty("Available", q.AvailableQty, primary: true),
            Qty("Opening Stock", q.OpeningStockQty),
            Qty("Stock Reduction", q.StockReductionQty),
            Qty("Purchased", q.PurchasedQty),
            Qty("Sold", q.SoldQty),
            Qty("Transfer In", q.TransferInQty),
            Qty("Transfer Out", q.TransferOutQty),
            Qty("Franchise Sale", q.FranchiseSaleQty),
            Qty("Sales Return", q.SalesReturnQty),
            Qty("Purchase Return", q.PurchaseReturnQty),
            Qty("Damaged / Loss", q.DamagedQty),
            Qty("Adjusted", q.AdjustedQty),
        };

        var val = new List<InventoryStatTile>
        {
            Val("Current Inventory Value", v.CurrentInventoryValue, primary: true),
            Val("Opening Stock Value", v.OpeningStockValue),
            Val("Stock Reduction Value", v.StockReductionValue),
            Val("Purchase Value", v.PurchaseValue),
            Val("Sales Value", v.SalesValue),
            Val("Transfer In Value", v.TransferInValue),
            Val("Transfer Out Value", v.TransferOutValue),
            Val("Franchise Sale Value", v.FranchiseSaleValue),
            Val("Sales Return Value", v.SalesReturnValue),
            Val("Purchase Return Value", v.PurchaseReturnValue),
            Val("Damaged Value", v.DamagedValue),
            Val("Adjustment Value", v.AdjustmentValue),
        };
        return (qty, val);
    }

    // -- Export (Excel / PDF): by-product grid as rows, the stat tiles + location cards as sections --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<InventoryProductRow>()
        .Text("Product", r => r.Name)
        .Text("Barcode", r => r.Barcode)
        .Text("Unit", r => r.Unit)
        .Decimal("Current Stock", r => r.CurrentStockQty, ExportTotal.Sum)
        .Decimal("Available", r => r.AvailableQty, ExportTotal.Sum)
        .Currency("Cost", r => r.InventoryCost)
        .Currency("Value", r => r.CurrentValue, ExportTotal.Sum)
        .Decimal("Opening Stock", r => r.OpeningStockQty, ExportTotal.Sum)
        .Decimal("Stock Reduction", r => r.StockReductionQty, ExportTotal.Sum)
        .Decimal("Purchased", r => r.PurchasedQty, ExportTotal.Sum)
        .Decimal("Sold", r => r.SoldQty, ExportTotal.Sum)
        .Decimal("Sales Return", r => r.SalesReturnQty, ExportTotal.Sum)
        .Decimal("Purchase Return", r => r.PurchaseReturnQty, ExportTotal.Sum)
        .Decimal("Transfer In", r => r.TransferInQty, ExportTotal.Sum)
        .Decimal("Transfer Out", r => r.TransferOutQty, ExportTotal.Sum)
        .Decimal("Franchise Sale", r => r.FranchiseSaleQty, ExportTotal.Sum)
        .Text("Stock Status", r => r.StockStatus)
        .Build();

    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    public override string ExportTitle => "Inventory / Stock Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var summary = await _inventory.GetSummaryAsync(query);
        var products = await _inventory.GetByProductAsync(query);

        var (qty, val) = BuildStatTiles(summary);
        var sections = new List<ExportSection>
        {
            new("Quantity Statistics", qty.Select(t => (t.Label, t.Value)).ToList()),
            new("Value Statistics", val.Select(t => (t.Label, t.Value)).ToList()),
        };
        if (summary.Cards.Count > 0)
            sections.Add(new ExportSection("Stock by Location", summary.Cards
                .Select(c => (c.Name, $"{ExportFormatting.FormatCell(ExportCellKind.Decimal, c.CurrentStockQty)} qty  |  {ExportFormatting.FormatInr(c.CurrentInventoryValue)}"))
                .ToList()));
        _exportSections = sections;

        return new ExportPage(products.Cast<object>().ToList(), products.Count);
    }

    private static InventoryStatTile Qty(string label, decimal value, bool primary = false) => new()
    {
        Label = label,
        Value = value.ToString("N0"),
        IsValue = false,
        IsPrimary = primary,
    };

    private static InventoryStatTile Val(string label, decimal value, bool primary = false) => new()
    {
        Label = label,
        Value = "₹ " + value.ToString("N2"),
        IsValue = true,
        IsPrimary = primary,
    };
}
