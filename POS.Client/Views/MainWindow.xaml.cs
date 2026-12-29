using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Cash;
using POS.Client.Views.Dashboard;
using POS.Client.Views.DeadStock;
using POS.Client.Views.Devices;
using POS.Client.Views.Expenses;
using POS.Client.Views.FranchiseSales;
using POS.Client.Views.BranchRequests;
using POS.Client.Views.Inventory;
using POS.Client.Views.InventoryLoss;
using POS.Client.Views.OtherIncome;
using POS.Client.Views.Parties;
using POS.Client.Views.Products;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;
using POS.Client.Views.Settings;
using POS.Client.Views.Staff;
using POS.Client.Views.StockAudits;
using POS.Client.Views.Transfers;

namespace POS.Client.Views;

public partial class MainWindow : Window
{
    private readonly INavigationService _navigationService;
    private readonly IPermissionService _permissions;
    private readonly IServiceProvider _serviceProvider;
    private readonly MainViewModel _viewModel;

    private const string HelpNavKey = "Help";

    // Navigation key of the screen on display (Help targets it) and the time of the
    // previous non-modifier key press (separates a typed '?' from a scanner burst).
    private string _screenKey = "Dashboard";
    private long _lastKeyMs;

    // Maps a navigation target to the RBAC module that gates it.
    // Targets absent from this map are unrestricted (e.g. Dashboard).
    private static readonly IReadOnlyDictionary<string, string> ViewModuleMap =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sales"]          = AppModules.Sales,
            ["FranchiseSale"]  = AppModules.FranchiseSales,
            [SaleBillingModes.WarehouseNavKey]       = AppModules.WarehouseSales,
            [SaleBillingModes.WarehouseReportNavKey] = AppModules.WarehouseSales,   // Stage 2: Warehouse Sale List
            ["Purchase"]       = AppModules.Purchases,
            ["PurchaseReturn"] = AppModules.Purchases,
            ["SaleReturn"]     = AppModules.Returns,
            ["SaleRefund"]     = AppModules.Returns,
            ["Inventory"]      = AppModules.Inventory,
            ["DeadStock"]      = AppModules.DeadStock,
            ["OtherIncome"]    = AppModules.OtherIncome,
            ["InventoryLoss"]  = AppModules.InventoryLoss,
            ["StockAudit"]     = AppModules.StockAudit,
            ["BranchRequests"] = AppModules.BranchRequests,
            ["Expenses"]       = AppModules.Expenses,
            ["TransferStock"]  = AppModules.Transfers,
            ["Products"]       = AppModules.Products,
            ["ItemList"]       = AppModules.Products,
            ["Users"]          = AppModules.Parties,
            ["Parties"]        = AppModules.Parties,
            ["Reports"]         = AppModules.Sales,
            ["SalesReport"]     = AppModules.Sales,
            ["PurchaseReport"]  = AppModules.Purchases,
            ["FranchiseReport"] = AppModules.FranchiseSales,
            ["ProfitReport"]    = AppModules.Sales,
            ["ProductSalesReport"]    = AppModules.Sales,
            ["SalespersonReport"]     = AppModules.Sales,
            ["SaleReturnReport"]      = AppModules.Sales,
            ["SaleRefundReport"]      = AppModules.Returns,
            ["CreditReport"]          = AppModules.Sales,
            ["CustomerContactsReport"] = AppModules.Sales,
            ["ProductPurchaseReport"] = AppModules.Purchases,
            ["TransferReport"]        = AppModules.Transfers,
            ["FranchiseAnalytics"]    = AppModules.FranchiseSales,
            ["InventoryReport"]       = AppModules.Inventory,
            ["ReorderAlerts"]         = AppModules.Inventory,
            ["PartyStatement"]        = AppModules.Parties,
            ["DayBook"]               = AppModules.Sales,
            ["WhatsAppUsage"]         = AppModules.Sales,
            ["AuditLog"]              = AppModules.AuditLogs,
            ["GstReports"]            = AppModules.GstReports,
            ["GstReconciliation"]     = AppModules.GstReports,
            // Settings module screens
            ["BusinessSettings"] = AppModules.Business,
            ["Warehouse"]        = AppModules.Warehouse,
            ["Stores"]           = AppModules.Stores,
            ["UserManagement"]   = AppModules.Users,
            ["Roles"]            = AppModules.Roles,
            ["FinancialYears"]   = AppModules.Business,
            // Staff Management module screens (module-scoped — managers allowed)
            ["StaffList"]        = AppModules.Staff,
            ["StaffAttendance"]  = AppModules.StaffAttendance,
            ["StaffSalary"]      = AppModules.StaffSalary,
            ["StaffSettlement"]  = AppModules.StaffSalary,
            ["StaffIncentive"]   = AppModules.StaffIncentive,
            ["StaffBonus"]       = AppModules.StaffIncentive,
            // Cash Management module screens (module-scoped — managers allowed)
            ["CashBank"]         = AppModules.CashBank,
            ["CashTally"]        = AppModules.CashSessions,
            ["CashExchanges"]    = AppModules.CashExchanges,
            ["CashAdvances"]     = AppModules.CashAdvances,
            [PaymentCorrectionConstants.NavKey] = AppModules.CashBank,
        };

    public MainWindow(MainViewModel viewModel, INavigationService navigationService,
        IPermissionService permissions, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _navigationService = navigationService;
        _permissions = permissions;
        _serviceProvider = serviceProvider;
        DataContext = viewModel;

        _navigationService.NavigationChanged += OnNavigationChanged;
        NavigateTo("Dashboard");
        _viewModel.SearchResultOpened += OnSearchResultOpened;

        SetupKeyBindings();

        Loaded += (_, _) =>
        {
            Focus();
            Keyboard.Focus(this);
        };
        // Reactivation (dialog closed, Alt+Tab) keeps the field the user was in; the window only
        // claims focus when nothing is focused, so shortcuts keep working without stealing input.
        Activated += (_, _) =>
        {
            if (!WindowFocusPolicy.ShouldClaimFocusOnActivate(Keyboard.FocusedElement, FocusManager.GetFocusedElement(this))) return;
            Focus();
            Keyboard.Focus(this);
        };
    }

    private void OnNavigationChanged(object? sender, string viewName) => NavigateTo(viewName);

    // Header quick-search: the target screen was just created (transient) and has not run its
    // Loaded/Init yet, so a pre-filter set here is honoured by its first load. If navigation was
    // denied (RBAC) the old screen is still shown and none of the VM checks below match.
    private void OnSearchResultOpened(object? sender, GlobalSearchResultItem item)
    {
        if (MainContent.Content is not FrameworkElement { DataContext: { } vm }) return;

        switch (item.Kind)
        {
            case Constants.GlobalSearchKind.Product when vm is ProductViewModel products:
                products.SearchQuery = item.LookupText;
                break;
            case Constants.GlobalSearchKind.Customer when vm is ViewModels.Reports.PartyStatementViewModel statement:
                statement.PreselectCustomer(item.Id, item.Title, item.Mobile);
                break;
            case Constants.GlobalSearchKind.Sale when vm is ViewModels.Reports.SalesReportViewModel sales:
                sales.SearchText = item.LookupText;
                break;
            case Constants.GlobalSearchKind.Purchase when vm is ViewModels.Reports.PurchaseReportViewModel purchases:
                purchases.SearchText = item.LookupText;
                break;
        }
    }

    // Warehouse-domain transaction screens that create documents — require the
    // CREATE action, not just read. This lets a store-scoped role read the matching
    // reports (e.g. Transfer / Franchise report) while being denied the screen that
    // raises the document. Purchase Return lives under the PURCHASES module.
    private static readonly HashSet<string> CreateGatedViews =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "FranchiseSale", SaleBillingModes.WarehouseNavKey, "Purchase", "PurchaseReturn", "TransferStock",
        };

    // Screens that change saved records: need the module's UPDATE action.
    private static readonly HashSet<string> UpdateGatedViews =
        new(StringComparer.OrdinalIgnoreCase) { PaymentCorrectionConstants.NavKey };

    // Head-office screens: reachable only by central users (no store) holding the module permission.
    // Super admin bypasses; store users are denied even when their role grants the module.
    private static readonly HashSet<string> CentralOnlyViews =
        new(StringComparer.OrdinalIgnoreCase)
        {
            SaleBillingModes.WarehouseNavKey, SaleBillingModes.WarehouseReportNavKey,
        };

    // Screens that combine several modules: one rule instead of one module in ViewModuleMap.
    private static readonly Dictionary<string, Func<IPermissionService, bool>> CombinedViews =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [CreditStatementConstants.NavKey] = ViewModels.Reports.CreditStatementActions.CanOpen,
        };

    // Central RBAC gate: block navigation to any module the user can't access.
    private bool IsNavigationAllowed(string viewName)
    {
        // Settings screens and the Monitor are super-admin only, regardless of module permissions.
        if (SuperAdminScreens.Contains(viewName)) return !SuperAdminScreens.IsBlocked(viewName, _permissions);
        if (SupplierScreens.IsBlocked(viewName, _permissions)) return false;
        if (CombinedViews.TryGetValue(viewName, out var canOpen)) return canOpen(_permissions);
        if (!ViewModuleMap.TryGetValue(viewName, out var module)) return true;
        if (CentralOnlyViews.Contains(viewName))
            return _permissions.CanUseWarehouseModule(module,
                CreateGatedViews.Contains(viewName) ? PermissionAction.Create : PermissionAction.Read);
        if (CreateGatedViews.Contains(viewName)) return _permissions.CanCreate(module);
        if (UpdateGatedViews.Contains(viewName)) return _permissions.CanUpdate(module);
        return _permissions.HasModule(module);
    }

    private void NavigateTo(string viewName)
    {
        if (!IsNavigationAllowed(viewName))
        {
            DialogService.Warning(
                "You don't have permission to access this module.",
                "Access Denied");
            if (MainContent.Content is null)
                MainContent.Content = _serviceProvider.GetService(typeof(DashboardView));
            return;
        }

        if (viewName != HelpNavKey) _screenKey = viewName;

        MainContent.Content = viewName switch
        {
            "Dashboard" => _serviceProvider.GetService(typeof(DashboardView)),
            "Sales"     => _serviceProvider.GetService(typeof(SalesView)),
            "FranchiseSale" => _serviceProvider.GetService(typeof(FranchiseSalesView)),
            // Same billing screen as "Sales", built with the warehouse (wholesale, head-office) profile.
            SaleBillingModes.WarehouseNavKey => _serviceProvider.GetRequiredService<SalesViewFactory>().CreateWarehouse(),
            "Purchase"  => _serviceProvider.GetService(typeof(PurchaseView)),
            "PurchaseReturn" => _serviceProvider.GetService(typeof(PurchaseReturnView)),
            "SaleReturn" => _serviceProvider.GetService(typeof(SaleReturnView)),
            "SaleRefund" => _serviceProvider.GetService(typeof(Views.SaleRefund.SaleRefundView)),
            "Inventory" => _serviceProvider.GetService(typeof(InventoryView)),
            "DeadStock" => _serviceProvider.GetService(typeof(DeadStockView)),
            "OtherIncome"    => _serviceProvider.GetService(typeof(OtherIncomeView)),
            "InventoryLoss"  => _serviceProvider.GetService(typeof(InventoryLossView)),
            "StockAudit"     => _serviceProvider.GetService(typeof(StockAuditView)),
            "BranchRequests" => _serviceProvider.GetService(typeof(BranchRequestView)),
            "Expenses"  => _serviceProvider.GetService(typeof(ExpenseView)),
            "SalesReport"     => _serviceProvider.GetService(typeof(Reports.SalesReportView)),
            "PurchaseReport"  => _serviceProvider.GetService(typeof(Reports.PurchaseReportView)),
            "FranchiseReport" => _serviceProvider.GetService(typeof(Reports.FranchiseReportView)),
            SaleBillingModes.WarehouseReportNavKey => _serviceProvider.GetService(typeof(Reports.WarehouseSaleReportView)),
            "ProfitReport"    => _serviceProvider.GetService(typeof(Reports.ProfitReportView)),
            "ProductSalesReport"    => _serviceProvider.GetService(typeof(Reports.ProductSalesReportView)),
            "SalespersonReport"     => _serviceProvider.GetService(typeof(Reports.SalespersonReportView)),
            "SaleReturnReport"      => _serviceProvider.GetService(typeof(Reports.SaleReturnReportView)),
            "SaleRefundReport"      => _serviceProvider.GetService(typeof(Reports.SaleRefundReportView)),
            "CreditReport"          => _serviceProvider.GetService(typeof(Reports.CreditReportView)),
            CreditStatementConstants.NavKey => _serviceProvider.GetService(typeof(Reports.CreditStatementView)),
            "CustomerContactsReport" => _serviceProvider.GetService(typeof(Reports.CustomerContactsReportView)),
            "ReorderAlerts"         => _serviceProvider.GetService(typeof(Reports.ReorderAlertView)),
            "PartyStatement"        => _serviceProvider.GetService(typeof(Reports.PartyStatementView)),
            "ProductPurchaseReport" => _serviceProvider.GetService(typeof(Reports.ProductPurchaseReportView)),
            "TransferReport"        => _serviceProvider.GetService(typeof(Reports.TransferReportView)),
            "FranchiseAnalytics"    => _serviceProvider.GetService(typeof(Reports.FranchiseAnalyticsReportView)),
            "InventoryReport"       => _serviceProvider.GetService(typeof(Reports.InventoryReportView)),
            "DayBook"               => _serviceProvider.GetService(typeof(Reports.DayBookReportView)),
            "WhatsAppUsage"         => _serviceProvider.GetService(typeof(Reports.WhatsAppUsageView)),
            "AuditLog"              => _serviceProvider.GetService(typeof(Reports.AuditLogView)),
            "GstReports"            => _serviceProvider.GetService(typeof(Reports.GstReportView)),
            "GstReconciliation"     => _serviceProvider.GetService(typeof(Reports.GstReconciliationView)),
            // Help is a window, not a screen: open it for the screen on display and keep that screen.
            HelpNavKey              => OpenHelpKeepingContent(),
            "Reports"         => _serviceProvider.GetService(typeof(Reports.SalesReportView)),
            "TransferStock" => _serviceProvider.GetService(typeof(TransferStockView)),
            "Products"  => _serviceProvider.GetService(typeof(ProductView)),
            "ItemList"  => _serviceProvider.GetService(typeof(ProductView)),
            "Users"     => _serviceProvider.GetService(typeof(PartyView)),
            "Parties"   => _serviceProvider.GetService(typeof(PartyView)),
            "NewParty"  => NewPartyAsSupplier(),
            "BusinessSettings" => _serviceProvider.GetService(typeof(BusinessSettingsView)),
            // Per-PC printer setup: open to every signed-in user (not in the module / super-admin maps).
            "PrinterSettings"  => _serviceProvider.GetService(typeof(PrinterSettingsView)),
            "Warehouse"        => _serviceProvider.GetService(typeof(WarehouseSettingsView)),
            "Stores"           => _serviceProvider.GetService(typeof(StoreSettingsView)),
            "UserManagement"   => _serviceProvider.GetService(typeof(UserSettingsView)),
            "Roles"            => _serviceProvider.GetService(typeof(RoleSettingsView)),
            "FinancialYears"   => _serviceProvider.GetService(typeof(FinancialYearView)),
            DeviceMonitorConstants.NavKey => _serviceProvider.GetService(typeof(DeviceMonitorView)),
            "StaffList"        => _serviceProvider.GetService(typeof(StaffListView)),
            "StaffAttendance"  => _serviceProvider.GetService(typeof(StaffAttendanceView)),
            "StaffSalary"      => _serviceProvider.GetService(typeof(StaffSalaryView)),
            "StaffSettlement"  => _serviceProvider.GetService(typeof(StaffSettlementView)),
            "StaffIncentive"   => _serviceProvider.GetService(typeof(StaffIncentiveView)),
            "StaffBonus"       => _serviceProvider.GetService(typeof(StaffBonusView)),
            "CashAdvances"     => _serviceProvider.GetService(typeof(CashAdvanceView)),
            "CashBank"         => _serviceProvider.GetService(typeof(CashBankView)),
            "CashTally"        => _serviceProvider.GetService(typeof(CashSessionView)),
            "CashExchanges"    => _serviceProvider.GetService(typeof(CashExchangeView)),
            PaymentCorrectionConstants.NavKey => _serviceProvider.GetService(typeof(PaymentCorrectionView)),
            _ => _serviceProvider.GetService(typeof(DashboardView))
        };
    }

    private object? OpenHelpKeepingContent()
    {
        _viewModel.OpenHelpCommand.Execute(_screenKey);
        return MainContent.Content;
    }

    // True when typing a character would go into a text field ('?' must stay typeable there).
    private static bool IsTextInputFocused() =>
        Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    private PartyView NewPartyAsSupplier()
    {
        var view = (PartyView)_serviceProvider.GetService(typeof(PartyView))!;
        if (view.DataContext is ViewModels.PartyViewModel vm)
            vm.PrepareNewSupplier();
        return view;
    }

    private void SetupKeyBindings()
    {
        PreviewKeyDown += (_, e) =>
        {
            // Letter shortcuts must never fire while typing (e.g. into the header search box).
            bool onDashboard = MainContent.Content is DashboardView && !IsTextInputFocused();

            long nowMs = Environment.TickCount64;
            bool typedFast = nowMs - _lastKeyMs <= ScanBurstDetector.MaxInterKeyMs;
            if (e.Key is not (Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
                              or Key.LeftAlt or Key.RightAlt or Key.System))
                _lastKeyMs = nowMs;

            switch (e.Key)
            {
                case Key.F1:
                    _navigationService.NavigateTo("Help");
                    e.Handled = true;
                    break;
                // '?' opens Help only outside text fields and not as part of a fast scanner burst.
                case Key.OemQuestion when Keyboard.Modifiers == ModifierKeys.Shift
                                          && !typedFast && !IsTextInputFocused():
                    _navigationService.NavigateTo("Help");
                    e.Handled = true;
                    break;
                case Key.F2:
                    // Views that handle F2 as Save via their own OnPreviewKeyDown must not be hijacked
                    // by the global "new sale" shortcut (PreviewKeyDown tunnels parent-first).
                    if (MainContent.Content is not SalesView
                        && MainContent.Content is not FranchiseSalesView
                        && MainContent.Content is not PurchaseView
                        && MainContent.Content is not PurchaseReturnView
                        && MainContent.Content is not SaleReturnView
                        && MainContent.Content is not Views.SaleRefund.SaleRefundView
                        && MainContent.Content is not ProductView
                        && MainContent.Content is not PartyView
                        && MainContent.Content is not TransferStockView
                        && MainContent.Content is not StaffListView
                        && MainContent.Content is not StaffAttendanceView
                        && MainContent.Content is not StaffIncentiveView
                        && MainContent.Content is not BusinessSettingsView
                        && MainContent.Content is not WarehouseSettingsView
                        && MainContent.Content is not StoreSettingsView
                        && MainContent.Content is not UserSettingsView
                        && MainContent.Content is not RoleSettingsView)
                    {
                        _navigationService.NavigateTo("Sales");
                        e.Handled = true;
                    }
                    break;
                case Key.K when Keyboard.Modifiers == ModifierKeys.Control:
                    GlobalSearch.FocusSearch();
                    e.Handled = true;
                    break;
                case Key.F9:
                    _navigationService.NavigateTo("Inventory");
                    e.Handled = true;
                    break;
                // Sale Return owns F10 (exchange search); let it reach that screen's own handler.
                case Key.F10 when MainContent.Content is not SaleReturnView:
                    _navigationService.NavigateTo("Reports");
                    e.Handled = true;
                    break;
                // Status-bar hints: Alt+1 Sale Bill, Alt+2 Purchase Bill, Alt+3 Dues & Receipts
                // (Sales List - open a credit bill - Settlement tab). Navigation is RBAC-guarded.
                case Key.System when e.SystemKey == Key.D1:
                    _navigationService.NavigateTo("Sales");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.D2:
                    _navigationService.NavigateTo("Purchase");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.D3:
                    _navigationService.NavigateTo("SalesReport");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.D4:
                    _navigationService.NavigateTo("AuditLog");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.D5:
                    _navigationService.NavigateTo("GstReports");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.D6:
                    _navigationService.NavigateTo("Help");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.F1:
                    _navigationService.NavigateTo("Help");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.C:
                    _viewModel.OpenCalculatorCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.H:
                    _navigationService.NavigateTo("Help");
                    e.Handled = true;
                    break;
                case Key.System when e.SystemKey == Key.F4:
                    e.Handled = true;
                    break;

                // Dashboard letter shortcuts — only fire when dashboard is active
                case Key.N when onDashboard:
                    _navigationService.NavigateTo("Sales");
                    e.Handled = true;
                    break;
                case Key.I when onDashboard:
                    _navigationService.NavigateTo("ItemList");
                    e.Handled = true;
                    break;
                case Key.S when onDashboard:
                    _navigationService.NavigateTo("Inventory");
                    e.Handled = true;
                    break;
                case Key.P when onDashboard:
                    _navigationService.NavigateTo("Purchase");
                    e.Handled = true;
                    break;
                case Key.U when onDashboard:
                    _navigationService.NavigateTo("Users");
                    e.Handled = true;
                    break;
                case Key.A when onDashboard:
                    _navigationService.NavigateTo("DayBook");
                    e.Handled = true;
                    break;
                case Key.R when onDashboard:
                    _navigationService.NavigateTo("Reports");
                    e.Handled = true;
                    break;
                case Key.W when onDashboard:
                    _navigationService.NavigateTo("About");
                    e.Handled = true;
                    break;
            }
        };
    }
}
