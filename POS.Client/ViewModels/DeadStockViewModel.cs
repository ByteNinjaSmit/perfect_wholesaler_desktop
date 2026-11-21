using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Views.DeadStock;

namespace POS.Client.ViewModels;

/// <summary>
/// Dead Stock Inventory screen — the SEPARATE damaged/returned-goods bucket.
///   Super admin -> location dropdown (Warehouse + each store), all operations.
///   Store user  -> pinned to own store (backend enforced), no dropdown.
/// </summary>
public partial class DeadStockViewModel : BaseViewModel, IExportableList
{
    private readonly IDeadStockService _deadStockService;
    private readonly IStoreService _storeService;
    private readonly IWarehouseService _warehouseService;
    private readonly IProductService _productService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 30;
    private bool _initialized;

    // ── Scope ──────────────────────────────────────────────────────────
    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private InventoryLocationOption? _selectedLocation;

    // ── Overview / KPIs ────────────────────────────────────────────────
    [ObservableProperty] private DeadStockOverview _overview = new();

    // ── Filters ────────────────────────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private DeadStockEnums.Option? _selectedStatusFilter;
    [ObservableProperty] private DeadStockEnums.Option? _selectedReasonFilter;

    // ── Pagination ─────────────────────────────────────────────────────
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isEmpty;

    // ── RBAC (per-action gates) ────────────────────────────────────────
    public bool CanCreate => _permissions.CanCreate(AppModules.DeadStock);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.DeadStock);
    public bool CanDelete => _permissions.CanDelete(AppModules.DeadStock);

    public ObservableCollection<InventoryLocationOption> Locations { get; } = new();
    public ObservableCollection<DeadStockEntry> Items { get; } = new();

    public IReadOnlyList<DeadStockEnums.Option> StatusFilters => DeadStockEnums.StatusFilterOptions;
    public IReadOnlyList<DeadStockEnums.Option> ReasonFilters => DeadStockEnums.ReasonFilterOptions;

    public DeadStockViewModel(
        IDeadStockService deadStockService,
        IStoreService storeService,
        IWarehouseService warehouseService,
        IProductService productService,
        IAuthService authService,
        IPermissionService permissions,
        ITabularExportService exporter)
    {
        _deadStockService = deadStockService;
        _storeService = storeService;
        _warehouseService = warehouseService;
        _productService = productService;
        _authService = authService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedStatusFilter = StatusFilters[0];
        _selectedReasonFilter = ReasonFilters[0];
    }

    // ═══════════════════════════════════════════════════════════════════
    // INIT
    // ═══════════════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task InitAsync()
    {
        if (_initialized) { await ReloadAsync(); return; }

        var user = _authService.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            await LoadLocationsAsync();
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }

        _initialized = true;
        await ReloadAsync();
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
        SelectedLocation = Locations[0];
    }

    // ═══════════════════════════════════════════════════════════════════
    // FILTER / SCOPE CHANGE
    // ═══════════════════════════════════════════════════════════════════
    partial void OnSelectedLocationChanged(InventoryLocationOption? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = ReloadAsync();
    }

    partial void OnSelectedStatusFilterChanged(DeadStockEnums.Option? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadEntriesAsync();
    }

    partial void OnSelectedReasonFilterChanged(DeadStockEnums.Option? value)
    {
        if (!_initialized) return;
        CurrentPage = 1;
        _ = LoadEntriesAsync();
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        CurrentPage = 1;
        await LoadEntriesAsync();
    }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        CurrentPage = 1;
        await LoadEntriesAsync();
    }

    [RelayCommand]
    public Task RefreshAsync() => ReloadAsync();

    // ═══════════════════════════════════════════════════════════════════
    // PAGINATION
    // ═══════════════════════════════════════════════════════════════════
    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadEntriesAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadEntriesAsync();
    }

    // ═══════════════════════════════════════════════════════════════════
    // LOAD
    // ═══════════════════════════════════════════════════════════════════
    private async Task ReloadAsync()
    {
        await Task.WhenAll(LoadOverviewAsync(), LoadEntriesAsync());
    }

    private async Task LoadOverviewAsync()
    {
        try
        {
            var storeId = IsSuperAdmin ? SelectedLocation?.StoreId : null;
            Overview = await _deadStockService.GetOverviewAsync(storeId);
        }
        catch (Exception ex)
        {
            SetError($"Failed to load overview: {ex.Message}");
        }
    }

    private async Task LoadEntriesAsync()
    {
        SetBusy(true, "Loading dead stock…");
        try
        {
            var storeId = IsSuperAdmin ? SelectedLocation?.StoreId : null;
            var warehouse = IsSuperAdmin && (SelectedLocation?.IsWarehouse ?? false);

            var result = await _deadStockService.GetEntriesAsync(
                storeId: storeId,
                warehouse: warehouse,
                status: SelectedStatusFilter?.Value,
                reason: SelectedReasonFilter?.Value,
                search: SearchQuery,
                page: CurrentPage,
                limit: PageSize);

            Items.Clear();
            foreach (var item in result.Items) Items.Add(item);

            TotalCount = result.TotalCount;
            TotalPages = Math.Max(1, result.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
            IsEmpty = Items.Count == 0;
        }
        catch (Exception ex)
        {
            SetError($"Failed to load dead stock: {ex.Message}");
            IsEmpty = Items.Count == 0;
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    // ═══════════════════════════════════════════════════════════════════
    // OPERATIONS
    // ═══════════════════════════════════════════════════════════════════
    [RelayCommand]
    private async Task AddAsync()
    {
        if (!CanCreate)
        {
            DialogService.Warning("You don't have permission to add dead stock.", "Access Denied");
            return;
        }

        var preselectedStore = IsSuperAdmin
            ? (SelectedLocation is { IsWarehouse: false } ? SelectedLocation.StoreId : null)
            : _authService.CurrentUser?.StoreId;
        var preferWarehouse = IsSuperAdmin && (SelectedLocation?.IsWarehouse ?? false);

        var dialog = new AddDeadStockWindow(
            _deadStockService, _productService, _storeService, _warehouseService,
            IsSuperAdmin, preselectedStore, preferWarehouse)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dialog.ShowDialog() == true)
        {
            // Refresh first so the new row and the count tiles are already live behind the message.
            await ReloadAsync();
            DialogService.Info("Dead stock entry added.", "Dead Stock");
        }
    }

    [RelayCommand]
    private void ViewDetail(DeadStockEntry? entry)
    {
        if (entry == null) return;
        new DeadStockDetailWindow(_deadStockService, entry.Id)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    [RelayCommand]
    private async Task MoveAsync(DeadStockEntry? entry)
    {
        if (entry == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!entry.IsInStock) { DialogService.Warning("Only in-stock entries can be moved.", "Dead Stock"); return; }

        var dialog = new MoveDeadStockWindow(_deadStockService, _storeService, _warehouseService, entry, IsSuperAdmin)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dialog.ShowDialog() == true)
        {
            DialogService.Info("Dead stock moved.", "Dead Stock");
            await ReloadAsync();
        }
    }

    [RelayCommand]
    private async Task AdjustQtyAsync(DeadStockEntry? entry)
    {
        if (entry == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!entry.IsInStock) { DialogService.Warning("Only in-stock entries can be adjusted.", "Dead Stock"); return; }

        var dlg = new Views.Common.TextInputDialog(
            "Adjust Quantity",
            $"New quantity for {entry.ProductName} (current {entry.Quantity:0.##}):",
            entry.Quantity.ToString("0.##"))
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() != true) return;
        if (!decimal.TryParse(dlg.Value, out var qty) || qty < 0)
        {
            DialogService.Warning("Enter a valid quantity.", "Dead Stock");
            return;
        }

        await RunAsync(async () =>
        {
            await _deadStockService.AdjustQuantityAsync(entry.Id, new AdjustDeadStockQtyRequest { Quantity = qty });
            await ReloadAsync();
        });
    }

    [RelayCommand]
    private Task WriteOffAsync(DeadStockEntry? entry) =>
        ChangeStatusAsync(entry, DeadStockEnums.StatusWrittenOff, "write off");

    [RelayCommand]
    private Task ReturnToVendorAsync(DeadStockEntry? entry) =>
        ChangeStatusAsync(entry, DeadStockEnums.StatusReturnedToVendor, "return to vendor");

    [RelayCommand]
    private Task MarkClearedAsync(DeadStockEntry? entry) =>
        ChangeStatusAsync(entry, DeadStockEnums.StatusCleared, "mark as cleared");

    [RelayCommand]
    private Task DisposeAsync(DeadStockEntry? entry) =>
        ChangeStatusAsync(entry, DeadStockEnums.StatusDisposed, "dispose");

    private async Task ChangeStatusAsync(DeadStockEntry? entry, string status, string verb)
    {
        if (entry == null) return;
        if (!CanUpdate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        if (!entry.IsInStock) { DialogService.Warning("Only in-stock entries can change status.", "Dead Stock"); return; }
        if (!DialogService.Confirm($"Are you sure you want to {verb} \"{entry.ProductName}\" ({entry.Quantity:0.##} {entry.Unit})?", "Confirm"))
            return;

        await RunAsync(async () =>
        {
            await _deadStockService.UpdateStatusAsync(entry.Id, new UpdateDeadStockStatusRequest { Status = status });
            await ReloadAsync();
        });
    }

    [RelayCommand]
    private async Task DeleteAsync(DeadStockEntry? entry)
    {
        if (entry == null) return;
        if (!CanDelete) { DialogService.Warning("You don't have permission to delete.", "Access Denied"); return; }
        if (!DialogService.Confirm($"Remove dead-stock entry for \"{entry.ProductName}\"? This cannot be undone.", "Confirm Delete"))
            return;

        await RunAsync(async () =>
        {
            await _deadStockService.DeleteAsync(entry.Id);
            await ReloadAsync();
        });
    }

    // Wraps an operation with busy state + uniform error surfacing.
    private async Task RunAsync(Func<Task> op)
    {
        SetBusy(true, "Working…");
        try { await op(); }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    private string? _exportStoreId;
    private bool _exportWarehouse;
    private string? _exportStatus;
    private string? _exportReason;
    private string _exportSearch = string.Empty;
    private string? _exportLocationName;

    public bool CanExport => _permissions.CanExport(AppModules.DeadStock);

    public string ExportTitle => "Dead Stock";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<DeadStockEntry>()
        .Text("Barcode", r => r.Barcode)
        .Text("Item", r => r.ProductName)
        .Text("Unit", r => r.Unit)
        .Decimal("Qty", r => r.Quantity, ExportTotal.Sum)
        .Currency("Cost Price", r => r.CostPrice)
        .Currency("Stock Value", r => r.StockValue, ExportTotal.Sum)
        .Text("Reason", r => r.Reason)
        .Text("Condition", r => r.Condition)
        .Text("Status", r => r.Status)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var summary = new List<(string, string)>();
        if (!string.IsNullOrWhiteSpace(_exportLocationName)) summary.Add(("Location", _exportLocationName));
        if (!string.IsNullOrWhiteSpace(_exportStatus)) summary.Add(("Status", _exportStatus));
        if (!string.IsNullOrWhiteSpace(_exportReason)) summary.Add(("Reason", _exportReason));
        if (!string.IsNullOrWhiteSpace(_exportSearch)) summary.Add(("Search", _exportSearch));
        return summary;
    }

    public void BeginExport()
    {
        _exportStoreId = IsSuperAdmin ? SelectedLocation?.StoreId : null;
        _exportWarehouse = IsSuperAdmin && (SelectedLocation?.IsWarehouse ?? false);
        _exportStatus = SelectedStatusFilter?.Value;
        _exportReason = SelectedReasonFilter?.Value;
        _exportSearch = SearchQuery?.Trim() ?? string.Empty;
        _exportLocationName = IsSuperAdmin ? SelectedLocation?.Name : ScopeLabel;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await _deadStockService.GetEntriesAsync(
            storeId: _exportStoreId,
            warehouse: _exportWarehouse,
            status: _exportStatus,
            reason: _exportReason,
            search: _exportSearch,
            page: page,
            limit: pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
