using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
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
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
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
        var q = s.Quantity;
        var v = s.Value;

        QtyTiles.Clear();
        QtyTiles.Add(Qty("Total Products", q.TotalProducts, primary: true));
        QtyTiles.Add(Qty("Current Stock", q.CurrentStockQty, primary: true));
        QtyTiles.Add(Qty("Available", q.AvailableQty, primary: true));
        QtyTiles.Add(Qty("Purchased", q.PurchasedQty));
        QtyTiles.Add(Qty("Sold", q.SoldQty));
        QtyTiles.Add(Qty("Transfer In", q.TransferInQty));
        QtyTiles.Add(Qty("Transfer Out", q.TransferOutQty));
        QtyTiles.Add(Qty("Franchise Sale", q.FranchiseSaleQty));
        QtyTiles.Add(Qty("Sales Return", q.SalesReturnQty));
        QtyTiles.Add(Qty("Purchase Return", q.PurchaseReturnQty));
        QtyTiles.Add(Qty("Damaged / Loss", q.DamagedQty));
        QtyTiles.Add(Qty("Adjusted", q.AdjustedQty));

        ValueTiles.Clear();
        ValueTiles.Add(Val("Current Inventory Value", v.CurrentInventoryValue, primary: true));
        ValueTiles.Add(Val("Purchase Value", v.PurchaseValue));
        ValueTiles.Add(Val("Sales Value", v.SalesValue));
        ValueTiles.Add(Val("Transfer In Value", v.TransferInValue));
        ValueTiles.Add(Val("Transfer Out Value", v.TransferOutValue));
        ValueTiles.Add(Val("Franchise Sale Value", v.FranchiseSaleValue));
        ValueTiles.Add(Val("Sales Return Value", v.SalesReturnValue));
        ValueTiles.Add(Val("Purchase Return Value", v.PurchaseReturnValue));
        ValueTiles.Add(Val("Damaged Value", v.DamagedValue));
        ValueTiles.Add(Val("Adjustment Value", v.AdjustmentValue));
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
