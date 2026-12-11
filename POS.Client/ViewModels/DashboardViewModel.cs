using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class DashboardViewModel : BaseViewModel
{
    private readonly IDashboardService _dashboardService;
    private readonly IInventoryService _inventoryService;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly INavigationService _navigationService;
    private readonly IProductService _productService;
    private readonly IExportService _exportService;
    private readonly IDashboardKpiService _kpiService;

    // KPI row constants.
    private const string CurrencyPrefix = "₹ ";
    private const string MoneyFormat = "N2";
    private const string NoDeltaText = "—";
    private const int MaxTopDebtors = 5;
    private const string ReorderAlertsNavKey = "ReorderAlerts";
    private int _kpiRequestId;

    // ── Tile / quick-action access (bound to button Visibility) ─────────────────
    // Document-raising quick actions are gated on CREATE, so a store-scoped role
    // that only reads reports never sees the Purchase / Franchise / Transfer /
    // Purchase-Return shortcuts.
    public bool CanSales          => _permissions.HasModule(AppModules.Sales);
    public bool CanProducts       => _permissions.HasModule(AppModules.Products);
    public bool CanInventory      => _permissions.HasModule(AppModules.Inventory);
    public bool CanPurchase       => _permissions.CanSeeSuppliers && _permissions.CanCreate(AppModules.Purchases);
    public bool CanParties        => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Parties);
    public bool CanReports        => _permissions.HasModule(AppModules.Sales);
    public bool CanDayBook        => _permissions.HasModule(AppModules.Sales);
    public bool CanWhatsAppUsage  => _permissions.HasModule(AppModules.Sales);
    public bool CanTransfers      => _permissions.CanCreate(AppModules.Transfers);
    public bool CanReturns        => _permissions.HasModule(AppModules.Returns);        // Sale Return
    public bool CanFranchiseSale  => _permissions.CanCreate(AppModules.FranchiseSales);
    public bool CanWarehouseSale  => _permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create);
    public bool CanPurchaseReturn => CanPurchase;

    [ObservableProperty] private decimal _todaySales;
    [ObservableProperty] private decimal _todayPurchase;
    [ObservableProperty] private int _totalProducts;
    [ObservableProperty] private int _lowStockCount;
    [ObservableProperty] private decimal _totalReceivable;
    [ObservableProperty] private decimal _totalPayable;
    [ObservableProperty] private string _currentDate = POS.Client.Helpers.IstDateTime.Now.ToString("dd MMMM yyyy");
    [ObservableProperty] private string _currentTime = POS.Client.Helpers.IstDateTime.Now.ToString("hh:mm tt");

    // Store scope for the inventory grid. Super admins pick a store; everyone
    // else is locked to their own store (combo disabled, backend enforces scope).
    [ObservableProperty] private ObservableCollection<Store> _stores = new();
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private bool _storeComboEnabled;

    public ObservableCollection<InventoryItem> StockRows { get; } = new();
    public ObservableCollection<StockItem> StockItems { get; } = new();
    public ObservableCollection<RecentSale> RecentSales { get; } = new();

    // KPI row (GET /dashboard/kpis) + Top Debtors card.
    public ObservableCollection<DashboardKpiTile> KpiTiles { get; } = new();
    public ObservableCollection<DashboardDebtorRow> TopDebtors { get; } = new();
    public bool HasTopDebtors => TopDebtors.Count > 0;

    public DashboardViewModel(
        IDashboardService dashboardService,
        IInventoryService inventoryService,
        IStoreService storeService,
        IAuthService authService,
        IPermissionService permissions,
        INavigationService navigationService,
        IProductService productService,
        IExportService exportService,
        IDashboardKpiService kpiService)
    {
        _dashboardService = dashboardService;
        _inventoryService = inventoryService;
        _storeService = storeService;
        _authService = authService;
        _permissions = permissions;
        _navigationService = navigationService;
        _productService = productService;
        _exportService = exportService;
        _kpiService = kpiService;

        ApplyKpis(null);
        StartClock();
    }

    /// <summary>Visible only when the role can export AND the inventory module has a live export registry entry.</summary>
    public bool CanExportInventory => _permissions.CanExport(AppModules.Inventory) && ExportableModules.IsSupported(AppModules.Inventory);

    [RelayCommand]
    private void ExportInventory()
    {
        if (!CanExportInventory) return;

        var filters = new Dictionary<string, string?>
        {
            ["storeId"] = StoreComboEnabled ? SelectedStore?.Id : null,
        };

        var dialog = new Views.Common.ExportDialog(
            _exportService, AppModules.Inventory, "Inventory / Stock", filters, financialYearId: null)
        {
            Owner = System.Windows.Application.Current.MainWindow,
        };
        dialog.ShowDialog();
    }

    // Reload the inventory grid whenever the super admin switches store.
    partial void OnSelectedStoreChanged(Store? value)
    {
        if (value != null)
        {
            _ = LoadStockRowsAsync();
            _ = LoadKpisAsync();
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        // Logout navigates back here with the token already cleared: nothing to load.
        if (!_authService.IsAuthenticated) return;

        SetBusy(true, "Loading dashboard...");
        try
        {
            await EnsureStoresLoadedAsync();

            var stats = await _dashboardService.GetStatsAsync();
            TodaySales = stats.TodaySales;
            TodayPurchase = stats.TodayPurchase;
            TotalProducts = stats.TotalProducts;
            LowStockCount = stats.LowStockCount;
            TotalReceivable = stats.TotalReceivable;
            TotalPayable = stats.TotalPayable;

            StockItems.Clear();
            foreach (var item in stats.LowStockItems) StockItems.Add(item);

            RecentSales.Clear();
            foreach (var sale in stats.RecentSales) RecentSales.Add(sale);

            await LoadStockRowsAsync();
            await LoadKpisAsync();
        }
        catch (Exception ex)
        {
            if (!_authService.IsAuthenticated) { SetBusy(false); return; }
            SetError($"Failed to load dashboard: {ex.Message}");
            LoadMockData();
        }
        finally
        {
            SetBusy(false);
        }
    }

    // Builds the store list once. Super admin → all stores (selectable);
    // store-scoped user → only their own store (combo disabled).
    private async Task EnsureStoresLoadedAsync()
    {
        if (Stores.Count > 0) return;

        var user = _authService.CurrentUser;
        if (user == null) return;

        if (_permissions.IsSuperAdmin)
        {
            var allStores = await _storeService.GetAllAsync();
            Stores = new ObservableCollection<Store>(allStores);
            StoreComboEnabled = true;
            SelectedStore = Stores.FirstOrDefault(); // triggers first stock load
        }
        else
        {
            var store = new Store
            {
                Id       = user.StoreId ?? string.Empty,
                Name     = user.StoreName ?? user.FirmName,
                IsActive = true,
            };
            Stores = new ObservableCollection<Store> { store };
            StoreComboEnabled = false;
            SelectedStore = store;
        }
    }

    // Loads the store-scoped inventory shown in the center grid.
    // Super admin → the selected store; scoped user → null (backend uses own scope).
    private async Task LoadStockRowsAsync()
    {
        if (!_authService.IsAuthenticated) return;
        try
        {
            string? storeId = StoreComboEnabled ? SelectedStore?.Id : null;

            var page = await _inventoryService.GetInventoryAsync(
                storeId: storeId, page: 1, limit: 500);

            StockRows.Clear();
            foreach (var item in page.Items) StockRows.Add(item);
        }
        catch (Exception ex)
        {
            // A 401 caused by logout (token cleared mid-flight) must stay silent.
            if (!_authService.IsAuthenticated) return;
            SetError($"Failed to load stock: {ex.Message}");
        }
    }

    // Loads the KPI row. Independent of the rest of the dashboard: a failure leaves
    // the tiles at zero without an error banner. A newer request supersedes an older
    // one so a quick store switch can't be overwritten by a slow earlier response.
    private async Task LoadKpisAsync()
    {
        if (!_authService.IsAuthenticated) return;
        int requestId = ++_kpiRequestId;
        try
        {
            string? storeId = StoreComboEnabled ? SelectedStore?.Id : null;
            var kpis = await _kpiService.GetKpisAsync(storeId);
            if (requestId == _kpiRequestId) ApplyKpis(kpis);
        }
        catch
        {
            if (requestId == _kpiRequestId) ApplyKpis(null);
        }
    }

    private void ApplyKpis(DashboardKpis? k)
    {
        k ??= new DashboardKpis();

        var sales = k.Sales;
        var (deltaText, deltaKind) = BuildSalesDelta(sales);

        KpiTiles.Clear();
        KpiTiles.Add(new DashboardKpiTile
        {
            Label = "Today's Sales",
            Value = Money(sales.Today.Amount),
            SubText = $"{sales.Today.Count} bills",
            DeltaText = deltaText,
            DeltaKind = deltaKind,
        });
        KpiTiles.Add(new DashboardKpiTile
        {
            Label = "Collections Today",
            Value = Money(k.CollectionsToday),
            SubText = "Received today",
        });
        KpiTiles.Add(new DashboardKpiTile
        {
            Label = "Purchases Today",
            Value = Money(k.PurchasesToday.Amount),
            SubText = $"{k.PurchasesToday.Count} bills",
        });
        KpiTiles.Add(new DashboardKpiTile
        {
            Label = "Dead Stock Value",
            Value = Money(k.DeadStockValue),
            SubText = "Stock not moving",
        });
        KpiTiles.Add(new DashboardKpiTile
        {
            Label = "Low Stock Items",
            Value = k.LowStockCount.ToString("N0"),
            SubText = "Below reorder level",
            NavigationKey = CanInventory ? ReorderAlertsNavKey : null,
        });

        TopDebtors.Clear();
        foreach (var d in k.TopDebtors.Take(MaxTopDebtors))
            TopDebtors.Add(new DashboardDebtorRow { Name = d.Name, Balance = Money(d.Balance) });
        OnPropertyChanged(nameof(HasTopDebtors));
    }

    private static string Money(decimal value) => CurrencyPrefix + value.ToString(MoneyFormat);

    // "—" when there is no yesterday baseline; otherwise a signed ▲ / ▼ percentage.
    private static (string Text, KpiDeltaKind Kind) BuildSalesDelta(DashboardKpiSales s)
    {
        if (s.Yesterday.Amount <= 0 || s.ChangePct is null) return (NoDeltaText, KpiDeltaKind.None);

        decimal pct = s.ChangePct.Value;
        if (pct > 0) return ($"▲ {pct:0.#}% vs yesterday", KpiDeltaKind.Up);
        if (pct < 0) return ($"▼ {Math.Abs(pct):0.#}% vs yesterday", KpiDeltaKind.Down);
        return ("0% vs yesterday", KpiDeltaKind.Flat);
    }

    // Clickable KPI tiles (currently Low Stock → Reorder Alerts).
    [RelayCommand]
    private void OpenKpiTarget(string? navigationKey)
    {
        if (string.IsNullOrEmpty(navigationKey)) return;
        _navigationService.NavigateTo(navigationKey);
    }

    [RelayCommand]
    public void NewBill() => _navigationService.NavigateTo("Sales");

    [RelayCommand]
    public void OpenFranchiseSale() => _navigationService.NavigateTo("FranchiseSale");

    [RelayCommand]
    public void OpenWarehouseSale() => _navigationService.NavigateTo(SaleBillingModes.WarehouseNavKey);

    [RelayCommand]
    public void OpenItemList() => _navigationService.NavigateTo("ItemList");

    [RelayCommand]
    public void OpenPurchase() => _navigationService.NavigateTo("Purchase");

    [RelayCommand]
    public void OpenReports() => _navigationService.NavigateTo("Reports");

    [RelayCommand]
    public void OpenDayBook() => _navigationService.NavigateTo("DayBook");

    [RelayCommand]
    public void OpenStock() => _navigationService.NavigateTo("Inventory");

    [RelayCommand]
    public void OpenUsers() => _navigationService.NavigateTo("Users");

    [RelayCommand]
    public void OpenTransferStock() => _navigationService.NavigateTo("TransferStock");

    [RelayCommand]
    public void OpenPurchaseReturn() => _navigationService.NavigateTo("PurchaseReturn");

    [RelayCommand]
    public void OpenSaleReturn() => _navigationService.NavigateTo("SaleReturn");

    [RelayCommand]
    public void OpenSaleRefund() => _navigationService.NavigateTo("SaleRefund");

    // WhatsApp Messages — read-only: template catalogue, purpose/usage/scope, and
    // the derived spend on outbound sale receipts.
    [RelayCommand]
    public void OpenWhatsAppUsage() => _navigationService.NavigateTo("WhatsAppUsage");

    // Single label: pick one product, then open the single-product print screen.
    [RelayCommand]
    public void OpenBarcodePrint()
    {
        var picker = new Views.Products.ProductPickerWindow(_productService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (picker.ShowDialog() == true && picker.SelectedProduct != null)
        {
            new Views.Products.BarcodePrintWindow(picker.SelectedProduct, _authService.CurrentUser, _storeService)
            {
                Owner = System.Windows.Application.Current.MainWindow
            }.ShowDialog();
        }
    }

    // Bulk labels: multi-product grid with per-row print quantity.
    [RelayCommand]
    public void OpenBulkBarcode()
    {
        new Views.Products.BulkBarcodeWindow(_inventoryService, _authService.CurrentUser, _storeService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    private void LoadMockData()
    {
        TodaySales = 15420.50m;
        TodayPurchase = 8200.00m;
        TotalProducts = 142;
        LowStockCount = 7;
        TotalReceivable = 45000m;
        TotalPayable = 12500m;

        StockItems.Clear();
        StockItems.Add(new StockItem { Id = 405, Name = "SHIRT", Batch = "", Stock = 1 });
        StockItems.Add(new StockItem { Id = 406, Name = "pant", Batch = "", Stock = -2 });
        StockItems.Add(new StockItem { Id = 406, Name = "pant", Batch = "", Stock = 0 });
        StockItems.Add(new StockItem { Id = 406, Name = "pant", Batch = "", Stock = 6 });
    }

    private void StartClock()
    {
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        timer.Tick += (_, _) =>
        {
            CurrentTime = POS.Client.Helpers.IstDateTime.Now.ToString("hh:mm tt");
            CurrentDate = POS.Client.Helpers.IstDateTime.Now.ToString("dd MMMM yyyy");
        };
        timer.Start();
    }
}
