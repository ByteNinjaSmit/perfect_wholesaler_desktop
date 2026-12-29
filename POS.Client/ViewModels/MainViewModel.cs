using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Auth;

namespace POS.Client.ViewModels;

public partial class MainViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissions;
    private readonly IServiceProvider _serviceProvider;
    private readonly IConnectivityService _connectivity;
    private readonly IUpdateService _updateService;

    // Guards against overlapping update flows (startup check racing a manual click).
    private bool _updateFlowOpen;

    /// <summary>Header quick-search box (products / customers / sales / purchases).</summary>
    public GlobalSearchViewModel Search { get; }

    /// <summary>
    /// Raised right after a quick-search result's screen was opened, so the shell can hand the
    /// freshly created screen its pre-filter (product text, bill no, customer).
    /// </summary>
    public event EventHandler<GlobalSearchResultItem>? SearchResultOpened;

    [ObservableProperty] private string _currentView = "Dashboard";
    [ObservableProperty] private string _firmName = "Perfect Wholesaler";
    [ObservableProperty] private string _currentUser = "Admin";
    [ObservableProperty] private string _currentTime = POS.Client.Helpers.IstDateTime.Now.ToString("hh:mm tt");
    [ObservableProperty] private string _currentDate = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy");

    // ── Network / server connectivity (navbar right corner) ─────────────────────
    [ObservableProperty] private string _netStatusText  = "Checking…";
    [ObservableProperty] private string _netColor       = "#9E9E9E";
    [ObservableProperty] private string _netDetail      = "Checking connection…";
    [ObservableProperty] private string _netLatencyText = string.Empty;

    // ── Top-menu module access (bound to button Visibility) ─────────────────────
    public bool CanParties  => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Parties);
    public bool CanBarcode   => _permissions.HasModule(AppModules.Products);
    public bool CanReports  => _permissions.HasModule(AppModules.Sales);
    // ── Reports dropdown sub-item access ─────────────────────────────────────────
    public bool CanSalesReport     => _permissions.HasModule(AppModules.Sales);
    public bool CanPurchaseReport  => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Purchases);
    public bool CanFranchiseReport => _permissions.HasModule(AppModules.FranchiseSales);
    // Profit report — same gate as sales; store-scoped users see only their own store (enforced server-side).
    public bool CanProfitReport    => _permissions.HasModule(AppModules.Sales);
    public bool CanProductSalesReport    => _permissions.HasModule(AppModules.Sales);
    // Salesperson report — same gate as sales; store-scoped users are locked to their own store.
    public bool CanSalespersonReport     => _permissions.HasModule(AppModules.Sales);
    // Sale Return Report — same gate as the sales report; store-scoped users are locked to their own store.
    public bool CanSaleReturnReport      => _permissions.HasModule(AppModules.Sales);
    public bool CanSaleRefundReport      => _permissions.HasModule(AppModules.Returns);
    public bool CanCreditReport          => _permissions.HasModule(AppModules.Sales);
    // Credit Statement spans several modules: shown when any of its sections is readable.
    public bool CanCreditStatement       => Reports.CreditStatementActions.CanOpen(_permissions);
    // Customer Contacts — same gate as the sales report; store-scoped users are locked to their own store.
    public bool CanCustomerContactsReport => _permissions.HasModule(AppModules.Sales);
    public bool CanProductPurchaseReport => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.Purchases);
    public bool CanTransferReport        => _permissions.HasModule(AppModules.Transfers);
    public bool CanFranchiseAnalytics    => _permissions.HasModule(AppModules.FranchiseSales);
    public bool CanInventoryReport       => _permissions.HasModule(AppModules.Inventory);
    // Reorder Alerts — same gate as the Inventory / Stock report (Inventory module READ).
    public bool CanReorderAlerts         => _permissions.HasModule(AppModules.Inventory);
    // Party Statement — Parties READ (the WhatsApp send button inside the screen additionally needs Parties UPDATE).
    public bool CanPartyStatement        => _permissions.HasModule(AppModules.Parties);
    // Day Book — same gate as sales; store-scoped users see only their own store (enforced server-side).
    public bool CanDayBook               => _permissions.HasModule(AppModules.Sales);
    // Audit Log / GST Returns — their own RBAC modules (granted to managers in Roles & Permissions).
    public bool CanAuditLog              => _permissions.HasModule(AppModules.AuditLogs);
    public bool CanGstReports            => _permissions.HasModule(AppModules.GstReports);
    // GST Reconciliation — same module gate as GST Returns; head-office only (purchase-side data).
    public bool CanGstReconciliation     => _permissions.CanSeeSuppliers && _permissions.HasModule(AppModules.GstReports);
    // The "Reports" button shows if any report is accessible.
    public bool CanReportsMenu => CanSalesReport || CanPurchaseReport || CanFranchiseReport || CanWarehouseSaleReport || CanProfitReport
                                  || CanProductSalesReport || CanSalespersonReport || CanSaleReturnReport || CanSaleRefundReport || CanCreditReport || CanCustomerContactsReport || CanProductPurchaseReport || CanTransferReport
                                  || CanFranchiseAnalytics || CanInventoryReport || CanDayBook
                                  || CanAuditLog || CanGstReports || CanGstReconciliation || CanPartyStatement || CanCreditStatement;
    // Dead Stock — top-level navbar entry (separate damaged/returns bucket).
    public bool CanDeadStock => _permissions.HasModule(AppModules.DeadStock);
    // Expenses — top-level navbar entry (payable accounts / settlements).
    public bool CanExpenses => _permissions.HasModule(AppModules.Expenses);

    // ── "Business Ops" dropdown access (module-scoped) ──
    public bool CanOtherIncome    => _permissions.HasModule(AppModules.OtherIncome);
    public bool CanInventoryLoss  => _permissions.HasModule(AppModules.InventoryLoss);
    public bool CanStockAudit     => _permissions.HasModule(AppModules.StockAudit);
    public bool CanBranchRequests => _permissions.HasModule(AppModules.BranchRequests);
    // The "Business Ops" button shows if any of its children are accessible.
    public bool CanBusinessOps    => CanOtherIncome || CanInventoryLoss || CanStockAudit || CanBranchRequests;

    // ── "Menu" dropdown sub-item access (transaction screens) ────────────────────
    // Transaction-creating screens are gated on CREATE (not just read): a role may
    // read a module's reports without being allowed to raise its documents.
    public bool CanSale           => _permissions.HasModule(AppModules.Sales);
    public bool CanPurchase       => _permissions.CanSeeSuppliers && _permissions.CanCreate(AppModules.Purchases);
    public bool CanReturns        => _permissions.HasModule(AppModules.Returns);   // Sale Return
    public bool CanPurchaseReturn => CanPurchase; // purchase returns live under PURCHASES
    public bool CanFranchise      => _permissions.CanCreate(AppModules.FranchiseSales);
    // Warehouse Selling — head-office (central) users only; the central-user check is inside the permission helper.
    public bool CanWarehouseSale  => _permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create);
    // Warehouse Sale List (Reports menu) — read-only access is enough; central users + super admin only.
    public bool CanWarehouseSaleReport => _permissions.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read);
    public bool CanItems          => _permissions.HasModule(AppModules.Products);
    public bool CanStock          => _permissions.HasModule(AppModules.Inventory);
    // The "Menu" button shows if any of its children are accessible.
    public bool CanMenu => CanSale || CanPurchase || CanReturns || CanPurchaseReturn
                           || CanFranchise || CanWarehouseSale || CanItems || CanStock
                           || CanBarcode || CanParties;
    // Settings is super-admin only — the whole menu + every sub-screen.
    public bool CanSettings => _permissions.IsSuperAdmin;

    // ── "Staff Management" dropdown access (module-scoped, not super-admin only) ──
    public bool CanStaffList       => _permissions.HasModule(AppModules.Staff);
    public bool CanStaffAttendance => _permissions.HasModule(AppModules.StaffAttendance);
    public bool CanStaffSalary     => _permissions.HasModule(AppModules.StaffSalary);
    public bool CanStaffIncentive  => _permissions.HasModule(AppModules.StaffIncentive);
    // Settling payable salary is a salary action, so it shares the salary module's access.
    public bool CanStaffSettlement => _permissions.HasModule(AppModules.StaffSalary);
    // The "Staff Management" button shows if any of its children are accessible.
    public bool CanStaffManagement => CanStaffList || CanStaffAttendance
                                      || CanStaffSalary || CanStaffIncentive || CanStaffSettlement;

    // ── "Cash Management" dropdown access (module-scoped, not super-admin only) ──
    public bool CanCashBank        => _permissions.HasModule(AppModules.CashBank);
    public bool CanCashTally       => _permissions.HasModule(AppModules.CashSessions);
    public bool CanCashExchanges   => _permissions.HasModule(AppModules.CashExchanges);
    public bool CanCashAdvances    => _permissions.HasModule(AppModules.CashAdvances);
    public bool CanPaymentCorrections => _permissions.CanUpdate(AppModules.CashBank);
    // The "Cash Management" button shows if any of its children are accessible.
    public bool CanCashManagement  => CanCashBank || CanCashTally
                                      || CanCashExchanges || CanCashAdvances || CanPaymentCorrections;

    // ── Settings sub-menu access (super-admin only) ──────────────────────────────
    public bool CanBusiness       => _permissions.IsSuperAdmin;
    public bool CanWarehouse      => _permissions.IsSuperAdmin;
    public bool CanStores         => _permissions.IsSuperAdmin;
    public bool CanUsers          => _permissions.IsSuperAdmin;
    public bool CanRoles          => _permissions.IsSuperAdmin;
    public bool CanFinancialYears => _permissions.IsSuperAdmin;
    /// <summary>Help ▸ Monitor: every computer running the app.</summary>
    public bool CanMonitor        => _permissions.IsSuperAdmin;

    /// <summary>Running build version, shown in the status bar and Help ▸ About.</summary>
    public string AppVersion => $"v{_updateService.CurrentVersion}";

    public MainViewModel(INavigationService navigationService, IAuthService authService,
        IPermissionService permissions, IServiceProvider serviceProvider,
        IConnectivityService connectivity, IUpdateService updateService,
        GlobalSearchViewModel globalSearch)
    {
        _navigationService = navigationService;
        _authService = authService;
        _permissions = permissions;
        _serviceProvider = serviceProvider;
        _connectivity = connectivity;
        _updateService = updateService;
        Search = globalSearch;
        Search.ResultActivated += (_, item) => OpenSearchResult(item);
        _navigationService.NavigationChanged += (_, view) => CurrentView = view;

        // Live network/server indicator.
        _connectivity.StatusChanged += (_, status) => ApplyConnectivity(status);
        ApplyConnectivity(_connectivity.Current);
        _connectivity.Start();

        // Re-evaluate menu access whenever the signed-in user changes (login / re-login).
        _authService.AuthStateChanged += (_, _) =>
        {
            RefreshAccess();
            _ = RefreshPrintBrandingAsync();
        };
        if (authService.CurrentUser != null) _ = RefreshPrintBrandingAsync();

        if (authService.CurrentUser != null)
            CurrentUser = authService.CurrentUser.FullName.Length > 0
                ? authService.CurrentUser.FullName
                : authService.CurrentUser.Username;

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            CurrentTime = POS.Client.Helpers.IstDateTime.Now.ToString("hh:mm tt");
            CurrentDate = POS.Client.Helpers.IstDateTime.Now.ToString("dd-MMM-yyyy");
        };
        timer.Start();
    }

    /// <summary>
    /// Load the business + per-store "Authorised Signatory" images into
    /// <see cref="PrintBranding"/> so every print window can stamp them.
    /// Best-effort — a failure just means bills print without a signature.
    /// </summary>
    public async Task RefreshPrintBrandingAsync()
    {
        if (_authService.CurrentUser == null) return;
        try
        {
            var businessService = (IBusinessService)_serviceProvider.GetService(typeof(IBusinessService))!;
            var storeService = (IStoreService)_serviceProvider.GetService(typeof(IStoreService))!;
            var business = await businessService.GetAsync();
            IReadOnlyList<Store> stores;
            try { stores = (await storeService.GetAllAsync()).ToList(); }
            catch { stores = new List<Store>(); }
            PrintBranding.Load(business, stores);
            PrintTemplateSettings.Load(business);
        }
        catch
        {
            // ignore — prints fall back to no signature
        }
    }

    // Maps a connectivity snapshot to the navbar indicator (text, color, tooltip).
    private void ApplyConnectivity(ConnectivityStatus s)
    {
        switch (s.Quality)
        {
            case ConnectionQuality.Excellent:
                NetStatusText = "Online"; NetColor = "#2E7D32"; break;
            case ConnectionQuality.Good:
                NetStatusText = "Online"; NetColor = "#43A047"; break;
            case ConnectionQuality.Poor:
                NetStatusText = "Slow"; NetColor = "#F9A825"; break;
            case ConnectionQuality.NoServer:
                NetStatusText = "No Server"; NetColor = "#C62828"; break;
            default:
                NetStatusText = "Offline"; NetColor = "#B71C1C"; break;
        }

        // Live latency shown in the badge only while the server is reachable.
        NetLatencyText = s.ServerUp ? $"{s.LatencyMs} ms" : string.Empty;

        NetDetail = s.Quality switch
        {
            ConnectionQuality.Offline =>
                "No network connection. This software needs internet to work.",
            ConnectionQuality.NoServer =>
                $"Network OK ({s.LocalIp}) but server '{s.ServerHost}' is unreachable.",
            _ =>
                $"Server: {s.ServerHost}  •  This PC: {s.LocalIp}  •  Latency: {s.LatencyMs} ms",
        };
    }

    // Tells the bound menu to re-query every Can* property after auth changes.
    private void RefreshAccess()
    {
        OnPropertyChanged(nameof(CanParties));
        OnPropertyChanged(nameof(CanBarcode));
        OnPropertyChanged(nameof(CanReports));
        OnPropertyChanged(nameof(CanReportsMenu));
        OnPropertyChanged(nameof(CanSalesReport));
        OnPropertyChanged(nameof(CanPurchaseReport));
        OnPropertyChanged(nameof(CanFranchiseReport));
        OnPropertyChanged(nameof(CanProfitReport));
        OnPropertyChanged(nameof(CanProductSalesReport));
        OnPropertyChanged(nameof(CanSalespersonReport));
        OnPropertyChanged(nameof(CanSaleReturnReport));
        OnPropertyChanged(nameof(CanSaleRefundReport));
        OnPropertyChanged(nameof(CanCreditReport));
        OnPropertyChanged(nameof(CanCreditStatement));
        OnPropertyChanged(nameof(CanCustomerContactsReport));
        OnPropertyChanged(nameof(CanProductPurchaseReport));
        OnPropertyChanged(nameof(CanTransferReport));
        OnPropertyChanged(nameof(CanFranchiseAnalytics));
        OnPropertyChanged(nameof(CanInventoryReport));
        OnPropertyChanged(nameof(CanReorderAlerts));
        OnPropertyChanged(nameof(CanPartyStatement));
        OnPropertyChanged(nameof(CanDayBook));
        OnPropertyChanged(nameof(CanAuditLog));
        OnPropertyChanged(nameof(CanGstReports));
        OnPropertyChanged(nameof(CanGstReconciliation));
        OnPropertyChanged(nameof(CanDeadStock));
        OnPropertyChanged(nameof(CanBusinessOps));
        OnPropertyChanged(nameof(CanOtherIncome));
        OnPropertyChanged(nameof(CanInventoryLoss));
        OnPropertyChanged(nameof(CanStockAudit));
        OnPropertyChanged(nameof(CanBranchRequests));
        OnPropertyChanged(nameof(CanExpenses));
        OnPropertyChanged(nameof(CanMenu));
        OnPropertyChanged(nameof(CanSale));
        OnPropertyChanged(nameof(CanPurchase));
        OnPropertyChanged(nameof(CanReturns));
        OnPropertyChanged(nameof(CanPurchaseReturn));
        OnPropertyChanged(nameof(CanFranchise));
        OnPropertyChanged(nameof(CanWarehouseSale));
        OnPropertyChanged(nameof(CanWarehouseSaleReport));
        OnPropertyChanged(nameof(CanItems));
        OnPropertyChanged(nameof(CanStock));
        OnPropertyChanged(nameof(CanSettings));
        OnPropertyChanged(nameof(CanBusiness));
        OnPropertyChanged(nameof(CanWarehouse));
        OnPropertyChanged(nameof(CanStores));
        OnPropertyChanged(nameof(CanUsers));
        OnPropertyChanged(nameof(CanRoles));
        OnPropertyChanged(nameof(CanFinancialYears));
        OnPropertyChanged(nameof(CanMonitor));
        OnPropertyChanged(nameof(CanStaffManagement));
        OnPropertyChanged(nameof(CanStaffList));
        OnPropertyChanged(nameof(CanStaffAttendance));
        OnPropertyChanged(nameof(CanStaffSalary));
        OnPropertyChanged(nameof(CanStaffSettlement));
        OnPropertyChanged(nameof(CanStaffIncentive));
        OnPropertyChanged(nameof(CanCashManagement));
        OnPropertyChanged(nameof(CanCashBank));
        OnPropertyChanged(nameof(CanCashTally));
        OnPropertyChanged(nameof(CanCashExchanges));
        OnPropertyChanged(nameof(CanCashAdvances));
        OnPropertyChanged(nameof(CanPaymentCorrections));
    }

    [RelayCommand] public void NavigateToDashboard() => _navigationService.NavigateTo("Dashboard");
    [RelayCommand] public void NavigateToSales() => _navigationService.NavigateTo("Sales");
    [RelayCommand] public void NavigateToFranchiseSale() => _navigationService.NavigateTo("FranchiseSale");
    [RelayCommand] public void NavigateToWarehouseSale() => _navigationService.NavigateTo(SaleBillingModes.WarehouseNavKey);
    [RelayCommand] public void NavigateToPurchase() => _navigationService.NavigateTo("Purchase");
    [RelayCommand] public void NavigateToPurchaseReturn() => _navigationService.NavigateTo("PurchaseReturn");
    [RelayCommand] public void NavigateToSaleReturn() => _navigationService.NavigateTo("SaleReturn");
    [RelayCommand] public void NavigateToSaleRefund() => _navigationService.NavigateTo("SaleRefund");
    [RelayCommand] public void NavigateToInventory() => _navigationService.NavigateTo("Inventory");
    [RelayCommand] public void NavigateToItemList() => _navigationService.NavigateTo("ItemList");
    [RelayCommand] public void NavigateToParties() => _navigationService.NavigateTo("Parties");
    [RelayCommand] public void NavigateToNewParty() => _navigationService.NavigateTo("NewParty");
    [RelayCommand] public void NavigateToReports() => _navigationService.NavigateTo("Reports");
    [RelayCommand] public void NavigateToSalesReport() => _navigationService.NavigateTo("SalesReport");
    [RelayCommand] public void NavigateToPurchaseReport() => _navigationService.NavigateTo("PurchaseReport");
    [RelayCommand] public void NavigateToFranchiseReport() => _navigationService.NavigateTo("FranchiseReport");
    [RelayCommand] public void NavigateToWarehouseSaleReport() => _navigationService.NavigateTo(SaleBillingModes.WarehouseReportNavKey);
    [RelayCommand] public void NavigateToProfitReport() => _navigationService.NavigateTo("ProfitReport");
    [RelayCommand] public void NavigateToProductSalesReport() => _navigationService.NavigateTo("ProductSalesReport");
    [RelayCommand] public void NavigateToSalespersonReport() => _navigationService.NavigateTo("SalespersonReport");
    [RelayCommand] public void NavigateToSaleReturnReport() => _navigationService.NavigateTo("SaleReturnReport");
    [RelayCommand] public void NavigateToSaleRefundReport() => _navigationService.NavigateTo("SaleRefundReport");
    [RelayCommand] public void NavigateToCreditReport() => _navigationService.NavigateTo("CreditReport");
    [RelayCommand] public void NavigateToCreditStatement() => _navigationService.NavigateTo(CreditStatementConstants.NavKey);
    [RelayCommand] public void NavigateToCustomerContactsReport() => _navigationService.NavigateTo("CustomerContactsReport");
    [RelayCommand] public void NavigateToProductPurchaseReport() => _navigationService.NavigateTo("ProductPurchaseReport");
    [RelayCommand] public void NavigateToTransferReport() => _navigationService.NavigateTo("TransferReport");
    [RelayCommand] public void NavigateToFranchiseAnalytics() => _navigationService.NavigateTo("FranchiseAnalytics");
    [RelayCommand] public void NavigateToInventoryReport() => _navigationService.NavigateTo("InventoryReport");
    [RelayCommand] public void NavigateToReorderAlerts() => _navigationService.NavigateTo("ReorderAlerts");
    [RelayCommand] public void NavigateToPartyStatement() => _navigationService.NavigateTo("PartyStatement");
    [RelayCommand] public void NavigateToDayBook() => _navigationService.NavigateTo("DayBook");
    [RelayCommand] public void NavigateToAuditLog() => _navigationService.NavigateTo("AuditLog");
    [RelayCommand] public void NavigateToGstReports() => _navigationService.NavigateTo("GstReports");
    [RelayCommand] public void NavigateToGstReconciliation() => _navigationService.NavigateTo("GstReconciliation");
    [RelayCommand] public void NavigateToDeadStock() => _navigationService.NavigateTo("DeadStock");
    [RelayCommand] public void NavigateToExpenses() => _navigationService.NavigateTo("Expenses");
    [RelayCommand] public void NavigateToOtherIncome() => _navigationService.NavigateTo("OtherIncome");
    [RelayCommand] public void NavigateToInventoryLoss() => _navigationService.NavigateTo("InventoryLoss");
    [RelayCommand] public void NavigateToStockAudit() => _navigationService.NavigateTo("StockAudit");
    [RelayCommand] public void NavigateToBranchRequests() => _navigationService.NavigateTo("BranchRequests");
    [RelayCommand] public void NavigateToSettings() => _navigationService.NavigateTo("BusinessSettings");

    // ── Settings sub-menu navigation ────────────────────────────────────────────
    [RelayCommand] public void NavigateToBusinessSettings() => _navigationService.NavigateTo("BusinessSettings");
    [RelayCommand] public void NavigateToPrinterSettings() => _navigationService.NavigateTo("PrinterSettings");
    [RelayCommand] public void NavigateToWarehouse() => _navigationService.NavigateTo("Warehouse");
    [RelayCommand] public void NavigateToStores() => _navigationService.NavigateTo("Stores");
    [RelayCommand] public void NavigateToUserManagement() => _navigationService.NavigateTo("UserManagement");
    [RelayCommand] public void NavigateToRoles() => _navigationService.NavigateTo("Roles");
    [RelayCommand] public void NavigateToFinancialYears() => _navigationService.NavigateTo("FinancialYears");

    [RelayCommand] public void NavigateToMonitor() => _navigationService.NavigateTo(DeviceMonitorConstants.NavKey);

    // ── Staff Management sub-menu navigation ─────────────────────────────────────
    [RelayCommand] public void NavigateToStaffList() => _navigationService.NavigateTo("StaffList");
    [RelayCommand] public void NavigateToStaffAttendance() => _navigationService.NavigateTo("StaffAttendance");
    [RelayCommand] public void NavigateToStaffSalary() => _navigationService.NavigateTo("StaffSalary");
    [RelayCommand] public void NavigateToStaffSettlement() => _navigationService.NavigateTo("StaffSettlement");
    [RelayCommand] public void NavigateToStaffIncentive() => _navigationService.NavigateTo("StaffIncentive");
    [RelayCommand] public void NavigateToStaffBonus() => _navigationService.NavigateTo("StaffBonus");

    // ── Cash Management sub-menu navigation ──────────────────────────────────────
    [RelayCommand] public void NavigateToCashBank() => _navigationService.NavigateTo("CashBank");
    [RelayCommand] public void NavigateToCashTally() => _navigationService.NavigateTo("CashTally");
    [RelayCommand] public void NavigateToCashExchanges() => _navigationService.NavigateTo("CashExchanges");
    [RelayCommand] public void NavigateToCashAdvances() => _navigationService.NavigateTo("CashAdvances");
    [RelayCommand] public void NavigateToPaymentCorrections() =>
        _navigationService.NavigateTo(PaymentCorrectionConstants.NavKey);

    // ── Header quick-search: open the screen that best shows the picked record ───
    private static string SearchTargetScreen(GlobalSearchKind kind) => kind switch
    {
        GlobalSearchKind.Product  => GlobalSearchConstants.ProductsScreen,
        GlobalSearchKind.Customer => GlobalSearchConstants.CustomerScreen,
        GlobalSearchKind.Sale     => GlobalSearchConstants.SalesScreen,
        _                         => GlobalSearchConstants.PurchasesScreen,
    };

    private void OpenSearchResult(GlobalSearchResultItem item)
    {
        // Goes through the shared nav, so the RBAC guard in the shell still applies.
        _navigationService.NavigateTo(SearchTargetScreen(item.Kind));
        SearchResultOpened?.Invoke(this, item);
    }

    [RelayCommand]
    public void OpenBarcodePrint()
    {
        var productService = (IProductService)_serviceProvider.GetService(typeof(IProductService))!;
        var storeService = (IStoreService)_serviceProvider.GetService(typeof(IStoreService))!;
        var picker = new Views.Products.ProductPickerWindow(productService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (picker.ShowDialog() == true && picker.SelectedProduct != null)
        {
            new Views.Products.BarcodePrintWindow(picker.SelectedProduct, _authService.CurrentUser, storeService)
            {
                Owner = System.Windows.Application.Current.MainWindow
            }.ShowDialog();
        }
    }

    [RelayCommand]
    public void OpenBulkBarcode()
    {
        var inventoryService = (IInventoryService)_serviceProvider.GetService(typeof(IInventoryService))!;
        var storeService = (IStoreService)_serviceProvider.GetService(typeof(IStoreService))!;
        new Views.Products.BulkBarcodeWindow(inventoryService, _authService.CurrentUser, storeService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    [RelayCommand]
    public void OpenLabelDesigner()
    {
        if (!CanBarcode)
        {
            DialogService.Warning("You do not have permission to access the Label Designer.", "Access Denied");
            return;
        }

        var store = (Services.Labels.ILabelTemplateStore)_serviceProvider.GetService(typeof(Services.Labels.ILabelTemplateStore))!;
        var productService = (IProductService?)_serviceProvider.GetService(typeof(IProductService));
        new Views.Labels.LabelDesignerWindow(store, _permissions, productService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        }.ShowDialog();
    }

    // ── Help ▸ shortcuts / how-to ───────────────────────────────────────────────

    private Views.Help.HelpWindow? _helpWindow;

    /// <summary>
    /// Opens the single, non-modal Help window on <paramref name="section"/>
    /// (a navigation key or <see cref="HelpTargets"/> value; null = current
    /// screen). If it is already open it is brought to the front and re-targeted.
    /// </summary>
    [RelayCommand]
    public void OpenHelp(string? section)
    {
        section ??= _navigationService.CurrentView;

        if (_helpWindow is null)
        {
            var window = (Views.Help.HelpWindow)_serviceProvider.GetService(typeof(Views.Help.HelpWindow))!;
            if (System.Windows.Application.Current?.MainWindow != null)
                window.Owner = System.Windows.Application.Current.MainWindow;
            window.Closed += (_, _) => _helpWindow = null;
            _helpWindow = window;
            window.Show();
        }

        _helpWindow.ShowSection(section);
    }

    // ── Smart Calculator (modal; pure computation, open to every logged-in user) ──

    private bool _calculatorOpen;

    [RelayCommand]
    public void OpenCalculator()
    {
        if (_calculatorOpen) return;
        _calculatorOpen = true;
        try
        {
            var window = (Views.Calculator.CalculatorWindow)_serviceProvider.GetService(typeof(Views.Calculator.CalculatorWindow))!;
            if (System.Windows.Application.Current?.MainWindow is { } owner && !ReferenceEquals(owner, window))
                window.Owner = owner;
            window.ShowDialog();
        }
        finally
        {
            _calculatorOpen = false;
        }
    }

    // ── Help ▸ auto-update ──────────────────────────────────────────────────────

    /// <summary>Help ▸ Check for Update — always gives the user feedback.</summary>
    [RelayCommand]
    private Task CheckForUpdate() => RunUpdateCheckAsync(silentWhenCurrent: false);

    /// <summary>
    /// Fired once shortly after startup (when <c>UpdateSettings:CheckOnStartup</c>
    /// is on). Prompts only if a newer build exists — stays silent otherwise.
    /// </summary>
    public Task RunStartupUpdateCheckAsync() => RunUpdateCheckAsync(silentWhenCurrent: true);

    private async Task RunUpdateCheckAsync(bool silentWhenCurrent)
    {
        if (_updateFlowOpen) return;
        _updateFlowOpen = true;
        try
        {
            var result = await _updateService.CheckForUpdatesAsync();

            if (result.UpdatesUnsupported)
            {
                if (!silentWhenCurrent)
                    DialogService.Info(
                        $"You are running Perfect Wholesaler POS v{result.CurrentVersion}.\n\n" +
                        "Automatic updates are available only in the installed version.",
                        "Check for Update");
                return;
            }

            if (result.Error is not null)
            {
                if (!silentWhenCurrent)
                    DialogService.Warning(
                        $"Could not check for updates:\n{result.Error}\n\nPlease try again later.",
                        "Check for Update");
                return;
            }

            if (!result.UpdateAvailable)
            {
                if (!silentWhenCurrent)
                    DialogService.Info(
                        $"Perfect Wholesaler POS v{result.CurrentVersion} is up to date.",
                        "Check for Update");
                return;
            }

            var dialog = new Views.Common.UpdateWindow(_updateService, result)
            {
                Owner = System.Windows.Application.Current.MainWindow
            };
            dialog.ShowDialog();
        }
        finally
        {
            _updateFlowOpen = false;
        }
    }

    /// <summary>
    /// Help ▸ Test Print: prints a marked sample bill through the real print window
    /// (template, terms, signature, QR) or the printer test page. Nothing is saved.
    /// </summary>
    [RelayCommand]
    private void TestPrint(string? kind) => TestPrintRunner.Run(kind);

    [RelayCommand]
    private void OpenAbout()
    {
        var about = new Views.Common.AboutWindow(_updateService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        var result = about.ShowDialog();

        if (result == true && about.CheckRequested)
            _ = RunUpdateCheckAsync(silentWhenCurrent: false);
    }

    // Called when the session expires mid-use — same path as a manual logout,
    // but invoked by the auth layer rather than the user clicking "Logout".
    public void ForceReLogin() => Logout();

    private bool _loggingOut;

    [RelayCommand]
    public void Logout()
    {
        // Re-entrancy guard: a session-expiry callback can fire while the login dialog is open.
        if (_loggingOut) return;
        _loggingOut = true;
        try
        {
            _authService.Logout();

            // Reset to a neutral screen so nothing from the old session (or typed text) is left behind.
            _navigationService.NavigateTo("Dashboard");

            // Hide the main window so the login window is the only thing in front; a visible,
            // ownerless main window used to stay on top and swallow the typed credentials.
            var mainWindow = System.Windows.Application.Current.MainWindow;
            mainWindow?.Hide();

            var loginWindow = (LoginWindow)_serviceProvider.GetService(typeof(LoginWindow))!;
            loginWindow.Loaded += (_, _) =>
            {
                loginWindow.Activate();
                loginWindow.Focus();
            };
            var result = loginWindow.ShowDialog();

            if (result == true)
            {
                if (_authService.CurrentUser != null)
                    CurrentUser = _authService.CurrentUser.FullName.Length > 0
                        ? _authService.CurrentUser.FullName
                        : _authService.CurrentUser.Username;
                mainWindow?.Show();
                mainWindow?.Activate();
                _navigationService.NavigateTo("Dashboard");
            }
            else
            {
                System.Windows.Application.Current.Shutdown();
            }
        }
        finally { _loggingOut = false; }
    }
}
