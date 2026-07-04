using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

// Stock / Inventory screen.
//   Super admin  -> location dropdown (Warehouse + each store), defaults to Warehouse.
//   Scoped user  -> no dropdown; backend pins the list to their own store.
public partial class InventoryViewModel : BaseViewModel
{
    private readonly IInventoryService _inventoryService;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;

    private const int PageSize = 30;
    private bool _initialized;

    // ── Scope ──────────────────────────────────────────────────────────
    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;

    [ObservableProperty] private InventoryLocationOption? _selectedLocation;

    // ── Filters ────────────────────────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private StockFilterOption? _selectedStockFilter;

    // ── Pagination ─────────────────────────────────────────────────────
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;

    // ── Valuation header (totals over ALL stock, not just the page) ──────
    [ObservableProperty] private decimal _totalStockQty;
    [ObservableProperty] private decimal _totalAvailableQty;
    [ObservableProperty] private decimal _totalPurchaseValue;
    [ObservableProperty] private decimal _totalSaleValue;

    /// <summary>Sale value − purchase value on available stock (gross potential margin).</summary>
    public decimal TotalPotentialMargin => TotalSaleValue - TotalPurchaseValue;

    partial void OnTotalSaleValueChanged(decimal value) => OnPropertyChanged(nameof(TotalPotentialMargin));
    partial void OnTotalPurchaseValueChanged(decimal value) => OnPropertyChanged(nameof(TotalPotentialMargin));

    public ObservableCollection<InventoryLocationOption> Locations { get; } = new();
    public ObservableCollection<InventoryItem> Items { get; } = new();

    public List<StockFilterOption> StockFilters { get; } = new()
    {
        new("All Stock", null),
        new("Low Stock", "low"),
        new("Out of Stock", "out"),
    };

    public InventoryViewModel(
        IInventoryService inventoryService,
        IStoreService storeService,
        IAuthService authService)
    {
        _inventoryService = inventoryService;
        _storeService = storeService;
        _authService = authService;
        _selectedStockFilter = StockFilters[0];
    }

    // ═══════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await LoadInventoryAsync(); return; }

        var user = _authService.CurrentUser;
        // Backend treats "no storeId on the principal" as central admin → mirror that.
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            await LoadLocationsAsync();
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName)
                ? "My Store"
                : user!.StoreName!;
        }

        _initialized = true;
        await LoadInventoryAsync();
    }

    private async Task LoadLocationsAsync()
    {
        Locations.Clear();
        Locations.Add(InventoryLocationOption.Warehouse());

        try
        {
            var stores = await _storeService.GetAllAsync();
            foreach (var store in stores)
                Locations.Add(InventoryLocationOption.ForStore(store));
        }
        catch (Exception ex)
        {
            SetError($"Failed to load stores: {ex.Message}");
        }

        SelectedLocation = Locations[0]; // default → Warehouse, matches backend default
    }

    // ═══════════════════════════════════════════════════════════════════
    // FILTER / SCOPE CHANGE HANDLERS
    // ═══════════════════════════════════════════════════════════════════

    partial void OnSelectedLocationChanged(InventoryLocationOption? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadInventoryAsync();
    }

    partial void OnSelectedStockFilterChanged(StockFilterOption? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadInventoryAsync();
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        CurrentPage = 1;
        await LoadInventoryAsync();
    }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        CurrentPage = 1;
        await LoadInventoryAsync();
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadInventoryAsync();

    // ═══════════════════════════════════════════════════════════════════
    // PAGINATION
    // ═══════════════════════════════════════════════════════════════════

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadInventoryAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadInventoryAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // LOAD
    // ═══════════════════════════════════════════════════════════════════

    private async Task LoadInventoryAsync()
    {
        SetBusy(true, "Loading inventory…");
        try
        {
            // Scoped users send no location params; backend pins to their store.
            var storeId   = IsSuperAdmin ? SelectedLocation?.StoreId : null;
            var warehouse = IsSuperAdmin && (SelectedLocation?.IsWarehouse ?? false);

            // Page of rows + whole-stock valuation totals in parallel.
            var listTask = _inventoryService.GetInventoryAsync(
                storeId: storeId,
                warehouse: warehouse,
                search: SearchQuery,
                stockFilter: SelectedStockFilter?.Value,
                page: CurrentPage,
                limit: PageSize);
            var summaryTask = _inventoryService.GetInventorySummaryAsync(
                storeId: storeId,
                warehouse: warehouse,
                search: SearchQuery,
                stockFilter: SelectedStockFilter?.Value);
            await Task.WhenAll(listTask, summaryTask);

            var result = listTask.Result;
            var summary = summaryTask.Result;

            Items.Clear();
            foreach (var item in result.Items) Items.Add(item);

            TotalStockQty      = summary.TotalQty;
            TotalAvailableQty  = summary.AvailableQty;
            TotalPurchaseValue = summary.PurchaseValue;
            TotalSaleValue     = summary.SaleValue;

            TotalCount  = result.TotalCount;
            TotalPages  = Math.Max(1, result.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty     = Items.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load inventory: {ex.Message}");
            IsEmpty = Items.Count == 0;
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }
}

// Stock-level filter shown in the header combo.
public class StockFilterOption
{
    public string Label { get; }
    public string? Value { get; }

    public StockFilterOption(string label, string? value)
    {
        Label = label;
        Value = value;
    }

    public override string ToString() => Label;
}
