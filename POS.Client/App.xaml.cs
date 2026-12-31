using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services;
using POS.Client.Services.Devices;
using POS.Client.Services.Preferences;
using POS.Client.Services.Export;
using POS.Client.Services.Help;
using POS.Client.Services.Interfaces;
using POS.Client.Services.Labels;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using POS.Client.ViewModels.Billing;
using POS.Client.ViewModels.Devices;
using POS.Client.ViewModels.Help;
using POS.Client.ViewModels.Reports;
using POS.Client.Views;
using POS.Client.Views.Auth;
using POS.Client.Views.Cash;
using POS.Client.Views.Dashboard;
using POS.Client.Views.DeadStock;
using POS.Client.Views.Devices;
using POS.Client.Views.Expenses;
using POS.Client.Views.FranchiseSales;
using POS.Client.Views.Help;
using POS.Client.Views.BranchRequests;
using POS.Client.Views.Inventory;
using POS.Client.Views.InventoryLoss;
using POS.Client.Views.OtherIncome;
using POS.Client.Views.Parties;
using POS.Client.Views.Products;
using POS.Client.Views.Purchase;
using POS.Client.Views.Reports;
using POS.Client.Views.Sales;
using POS.Client.Views.Settings;
using POS.Client.Views.Staff;
using POS.Client.Views.StockAudits;
using POS.Client.Views.Transfers;

namespace POS.Client;

public partial class App : Application
{
    public static IServiceProvider? ServiceProvider { get; private set; }

    private ServiceProvider _serviceProvider = null!;
    private bool _handlingSessionExpiry;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AutomationCaptureHelper.Start();
        WindowScaler.Attach();   // screen size setting: before the first window shows
        DataGridFitter.Attach(); // every grid's columns follow their text and the room there is

        // Prevent WPF auto-shutdown when LoginWindow closes (no open windows momentarily)
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var configBuilder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false);
#if !DEBUG
        // Release builds overlay production settings (points at live backend)
        configBuilder.AddJsonFile("appsettings.Production.json", optional: true);
#endif
        var config = configBuilder.Build();
        PrintOutputSettings.Load(config);   // printer name / PDF folder / always-PDF

        var services = new ServiceCollection();
        ConfigureServices(services, config);
        _serviceProvider = services.BuildServiceProvider();
        ServiceProvider = _serviceProvider;

        // Monitor heartbeat follows the session, so it must be listening before one is restored.
        _serviceProvider.GetRequiredService<DeviceHeartbeatService>().Start();

        // Try restoring persisted session — skips login if token is still valid
        var authService = _serviceProvider.GetRequiredService<IAuthService>();
        if (await authService.TryRestoreSessionAsync())
        {
            WireSessionExpiry(authService);
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            Application.Current.MainWindow = mainWindow;
            mainWindow.Show();
            ScheduleStartupUpdateCheck();
            return;
        }

        var loginWindow = _serviceProvider.GetRequiredService<LoginWindow>();
        var loggedIn = loginWindow.ShowDialog();

        if (loggedIn == true)
        {
            WireSessionExpiry(authService);
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            Application.Current.MainWindow = mainWindow;
            mainWindow.Show();
            ScheduleStartupUpdateCheck();
        }
        else
        {
            Shutdown();
        }
    }

    // Fire-and-forget: after a short grace delay, let MainViewModel probe the
    // release feed. Only prompts if a newer build is available; no-ops entirely
    // for portable/dev builds or when CheckOnStartup is off.
    private void ScheduleStartupUpdateCheck()
    {
        var updateService = _serviceProvider.GetRequiredService<IUpdateService>();
        if (!updateService.CheckOnStartup || !updateService.CanApplyUpdates) return;

        var mainVm = _serviceProvider.GetRequiredService<MainViewModel>();
        _ = Dispatcher.InvokeAsync(async () =>
        {
            await Task.Delay(UpdateConstants.StartupCheckDelay);
            await mainVm.RunStartupUpdateCheckAsync();
        });
    }

    // When the session can no longer be refreshed mid-use, tell the user and
    // route them back to login instead of leaving silently-failing screens open.
    private void WireSessionExpiry(IAuthService authService)
    {
        authService.SessionExpired += (_, _) =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_handlingSessionExpiry) return;
                _handlingSessionExpiry = true;
                try
                {
                    DialogService.Warning(
                        "Your session has expired. Please sign in again.",
                        "Session Expired");

                    var mainVm = _serviceProvider.GetService<MainViewModel>();
                    mainVm?.ForceReLogin();
                }
                finally { _handlingSessionExpiry = false; }
            });
        };
    }

    private static void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        // Make configuration injectable (e.g. ConnectivityService reads BaseUrl).
        services.AddSingleton<IConfiguration>(config);

        var baseUrl = config["ApiSettings:BaseUrl"] ?? "http://localhost:5000/api";
        var timeout = int.Parse(config["ApiSettings:Timeout"] ?? "30");

        // Auth HTTP client (no auth handler — used for login itself)
        services.AddHttpClient("POSAuth", client =>
        {
            client.BaseAddress = new Uri(baseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(timeout);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        })
        .AddHttpMessageHandler(() => new ServerClockHandler());

        // Authenticated HTTP client — attaches JWT to every request
        services.AddTransient<AuthenticatedHttpHandler>();
        services.AddHttpClient("POS", client =>
        {
            client.BaseAddress = new Uri(baseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(timeout);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        })
        .AddHttpMessageHandler<AuthenticatedHttpHandler>()
        .AddHttpMessageHandler(() => new ServerClockHandler());

        // Services
        services.AddSingleton<AuthService>(sp => new AuthService(sp.GetRequiredService<IHttpClientFactory>()));
        services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<AuthService>());
        services.AddSingleton<IReportingSession>(sp => sp.GetRequiredService<AuthService>());
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IConnectivityService, ConnectivityService>();
        services.AddSingleton<IUpdateService, UpdateService>();
        services.AddTransient<IProductService, ProductService>();
        services.AddTransient<IPurchaseExcelImportService, POS.Client.Services.Import.PurchaseExcelImportService>();
        services.AddTransient<ICustomerService, CustomerService>();
        services.AddTransient<ISalesService, SalesService>();
        services.AddTransient<IFranchiseSalesService, FranchiseSalesService>();
        services.AddTransient<IBillBalanceService, BillBalanceService>();
        services.AddTransient<IWarehouseSalesService, WarehouseSalesService>();
        services.AddTransient<IPurchaseService, PurchaseService>();
        services.AddTransient<IPurchaseReturnService, PurchaseReturnService>();
        services.AddTransient<IInventoryService, InventoryService>();
        services.AddTransient<IDashboardService, DashboardService>();
        services.AddTransient<IDashboardKpiService, DashboardKpiService>();
        services.AddTransient<IStoreService, StoreService>();
        services.AddTransient<IPartyService, PartyService>();
        services.AddTransient<IPaymentReminderService, PaymentReminderService>();
        services.AddTransient<ICashBankService, CashBankService>();
        services.AddTransient<ICashSessionService, CashSessionService>();
        services.AddTransient<ICashExchangeService, CashExchangeService>();
        services.AddTransient<IPaymentCorrectionService, PaymentCorrectionService>();
        services.AddTransient<OpsApiClient>();
        services.AddTransient<IOtherIncomeService, OtherIncomeService>();
        services.AddTransient<ISaleRefundService, SaleRefundService>();
        services.AddTransient<IInventoryLossService, InventoryLossService>();
        services.AddTransient<IStockAuditService, StockAuditService>();
        services.AddTransient<IBranchRequestService, BranchRequestService>();
        services.AddTransient<IStockLocationProvider, StockLocationProvider>();
        services.AddTransient<IOpeningStockService, OpeningStockService>();
        services.AddTransient<IOpeningStockExcelImportService, POS.Client.Services.Import.OpeningStockExcelImportService>();
        services.AddTransient<IOpeningStockDialogService, OpeningStockDialogService>();
        services.AddTransient<IStockReductionService, StockReductionService>();
        services.AddTransient<IStockReductionExcelImportService, POS.Client.Services.Import.StockReductionExcelImportService>();
        services.AddTransient<IStockReductionDialogService, StockReductionDialogService>();
        services.AddTransient<ITransferService, TransferService>();
        services.AddTransient<IBusinessService, BusinessService>();
        services.AddTransient<IWarehouseService, WarehouseService>();
        services.AddTransient<IUploadService, UploadService>();
        services.AddTransient<IUserService, UserService>();
        services.AddTransient<IRoleService, RoleService>();
        services.AddTransient<IRolePresetDialogService, RolePresetDialogService>();
        services.AddTransient<IFinancialYearService, FinancialYearService>();
        services.AddTransient<IStaffService, StaffService>();
        services.AddTransient<IStaffIncentiveService, StaffIncentiveService>();
        services.AddTransient<IStaffBonusService, StaffBonusService>();
        services.AddTransient<ICashAdvanceService, CashAdvanceService>();
        services.AddTransient<IStaffSettlementService, StaffSettlementService>();
        services.AddTransient<IStaffOverviewService, StaffOverviewService>();
        services.AddTransient<IStaffDialogs, StaffDialogs>();
        services.AddSingleton(_ => new StaffScreenPreferences());
        services.AddTransient<IStaffAttendanceBoardService, StaffAttendanceBoardService>();
        services.AddTransient<IStaffMoneyService, StaffMoneyService>();
        services.AddTransient<ISalarySlipLauncher, Views.Staff.SalarySlipLauncher>();
        services.AddTransient<IDeadStockService, DeadStockService>();
        services.AddTransient<IExpenseService, ExpenseService>();
        services.AddTransient<IProfitReportService, ProfitReportService>();
        services.AddTransient<ISalespersonReportService, SalespersonReportService>();
        services.AddTransient<ICustomerContactsReportService, CustomerContactsReportService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IExternalLinkOpener, ShellLinkOpener>();
        services.AddTransient<IMessageTemplateService, MessageTemplateService>();
        services.AddTransient<IMessageDialogService, MessageDialogService>();
        services.AddTransient<IStatementNavigator, StatementNavigator>();
        services.AddTransient<ISaleReturnReportService, SaleReturnReportService>();
        services.AddTransient<ICreditSaleReportService, CreditSaleReportService>();
        services.AddTransient<ICreditStatementService, CreditStatementService>();
        services.AddTransient<CreditStatementActions>();
        services.AddTransient<IReorderAlertService, ReorderAlertService>();
        services.AddTransient<IPartyStatementService, PartyStatementService>();
        services.AddTransient<IPartyLedgerService, PartyLedgerService>();
        services.AddTransient<LegacyPartyLedger>();
        services.AddTransient<ViewModels.Reports.LedgerBillLoader>();
        services.AddTransient<ISupplierAccountsService, SupplierAccountsService>();
        services.AddTransient<IReportAnalyticsService, ReportAnalyticsService>();
        services.AddTransient<IProductReportService, ReportAnalyticsService>();
        services.AddTransient<IInventoryReportService, InventoryReportService>();
        services.AddTransient<IDayBookReportService, DayBookReportService>();
        services.AddTransient<IWhatsAppUsageService, WhatsAppUsageService>();
        services.AddTransient<IReportShareService, ReportShareService>();
        services.AddTransient<IExportService, ExportService>();
        services.AddSingleton<IHelpContentService, HelpContentService>();
        services.AddSingleton<ShortcutRegistry>();
        services.AddTransient<ITabularExportService, TabularExportService>();
        services.AddTransient<IAuditLogService, AuditLogService>();
        services.AddTransient<IGlobalSearchService, GlobalSearchService>();
        services.AddTransient<IGstReportService, GstReportService>();
        services.AddTransient<IGstReconciliationService, GstReconciliationService>();
        services.AddSingleton<ILabelTemplateStore, LabelTemplateStore>();

        // Monitor: this computer's heartbeat (singletons: one loop per app).
        services.AddSingleton<DeviceIdentity>();
        services.AddSingleton<ISystemInfoReader, SystemInfoReader>();
        services.AddSingleton<PrinterInventory>();
        services.AddSingleton<PeripheralScanner>();
        services.AddSingleton<IHardwareSource, HardwareProbe>();
        services.AddSingleton<IHeartbeatPayloadSource, HeartbeatPayloadBuilder>();
        services.AddSingleton<IHeartbeatSender, HeartbeatSender>();
        services.AddSingleton<IHeartbeatClock, HeartbeatClock>();
        services.AddSingleton<DeviceHeartbeatService>();
        services.AddTransient<IDeviceMonitorService, DeviceMonitorService>();

        // Per-device billing memory + offline lookup cache (Sale Invoice / Franchise / Sale Return).
        services.AddSingleton<IUserScopeKeyProvider, UserScopeKeyProvider>();
        services.AddSingleton<IFirmSelectionStore>(sp =>
            new FirmSelectionStore(sp.GetRequiredService<IUserScopeKeyProvider>()));
        services.AddSingleton<IBillingLookupCache>(sp => new BillingLookupCache(
            sp.GetRequiredService<IStoreService>(),
            sp.GetRequiredService<IWarehouseService>(),
            sp.GetRequiredService<ICashBankService>(),
            sp.GetRequiredService<IUserScopeKeyProvider>()));

        // ViewModels
        services.AddSingleton<GlobalSearchViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<DashboardViewModel>();
        // The retail Sale Invoice is the default billing profile; Warehouse Selling builds its own
        // SalesViewModel through SalesViewFactory (same screen, SaleBillingProfiles.Warehouse).
        services.AddTransient<SalesViewModel>(sp =>
            ActivatorUtilities.CreateInstance<SalesViewModel>(sp, SaleBillingProfiles.Retail(sp)));
        services.AddTransient<SalesViewFactory>();
        services.AddTransient<FranchiseSalesViewModel>();
        services.AddTransient<PurchaseViewModel>();
        services.AddTransient<PurchaseReturnViewModel>();
        services.AddTransient<SaleReturnModuleViewModel>();
        services.AddTransient<ProductViewModel>();
        services.AddTransient<InventoryViewModel>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<SaleReturnViewModel>();
        services.AddTransient<PartyViewModel>();
        services.AddTransient<PaymentReminderViewModel>();
        services.AddTransient<PaymentReminderHistoryViewModel>();
        services.AddTransient<TransferStockViewModel>();
        services.AddTransient<BusinessSettingsViewModel>();
        services.AddTransient<PrinterSettingsViewModel>();
        services.AddTransient<WarehouseSettingsViewModel>();
        services.AddTransient<StoreSettingsViewModel>();
        services.AddTransient<UserSettingsViewModel>();
        services.AddTransient<RoleSettingsViewModel>();
        services.AddTransient<FinancialYearViewModel>();
        services.AddTransient<StaffHubViewModel>();
        services.AddTransient<StaffOverviewTabViewModel>();
        services.AddTransient<StaffPersonPanelViewModel>();
        services.AddTransient<StaffActionRunner>();
        services.AddTransient<StaffAttendanceTabViewModel>();
        services.AddTransient<StaffSalaryViewModel>();
        services.AddTransient<StaffIncentivesViewModel>();
        services.AddTransient<StaffMoneyTabViewModel>();
        services.AddTransient<StaffMonthCalendarViewModel>();
        services.AddTransient<StaffPersonMoneyViewModel>();
        services.AddTransient<CashAdvanceViewModel>();
        services.AddTransient<CashBankViewModel>();
        services.AddTransient<CashSessionViewModel>();
        services.AddTransient<CashExchangeViewModel>();
        services.AddTransient<PaymentCorrectionViewModel>();
        services.AddTransient<OtherIncomeViewModel>();
        services.AddTransient<SaleRefundViewModel>();
        services.AddTransient<InventoryLossViewModel>();
        services.AddTransient<StockAuditViewModel>();
        services.AddTransient<BranchRequestViewModel>();
        services.AddTransient<DeadStockViewModel>();
        services.AddTransient<ExpenseViewModel>();
        services.AddTransient<SalesReportViewModel>();
        services.AddTransient<PurchaseReportViewModel>();
        services.AddTransient<FranchiseReportViewModel>();
        services.AddTransient<WarehouseSaleReportViewModel>();
        services.AddTransient<ProfitReportViewModel>();
        services.AddTransient<SalespersonReportViewModel>();
        services.AddTransient<CustomerContactsReportViewModel>();
        services.AddTransient<SaleReturnReportViewModel>();
        services.AddTransient<SaleRefundReportViewModel>();
        services.AddTransient<CreditReportViewModel>();
        services.AddTransient<CreditStatementViewModel>();
        services.AddTransient<ReorderAlertViewModel>();
        services.AddTransient<PartyStatementViewModel>();
        services.AddTransient<ProductSalesReportViewModel>();
        services.AddTransient<ProductPurchaseReportViewModel>();
        services.AddTransient<TransferReportViewModel>();
        services.AddTransient<FranchiseAnalyticsReportViewModel>();
        services.AddTransient<InventoryReportViewModel>();
        services.AddTransient<DayBookReportViewModel>();
        services.AddTransient<WhatsAppUsageViewModel>();
        services.AddTransient<HelpViewModel>();
        services.AddTransient<DeviceMonitorViewModel>();
        services.AddTransient<AuditLogViewModel>();
        services.AddTransient<GstReportViewModel>();
        services.AddTransient<GstReconciliationViewModel>();
        services.AddTransient<CalculatorViewModel>();

        // Views
        services.AddSingleton<MainWindow>();
        services.AddTransient<LoginWindow>();
        services.AddTransient<DashboardView>();
        services.AddTransient<SalesView>();
        services.AddTransient<FranchiseSalesView>();
        services.AddTransient<PurchaseView>();
        services.AddTransient<PurchaseReturnView>();
        services.AddTransient<SaleReturnView>();
        services.AddTransient<ProductView>();
        services.AddTransient<InventoryView>();
        services.AddTransient<PartyView>();
        services.AddTransient<PaymentReminderWindow>();
        services.AddTransient<TransferStockView>();
        services.AddTransient<BusinessSettingsView>();
        services.AddTransient<PrinterSettingsView>();
        services.AddTransient<WarehouseSettingsView>();
        services.AddTransient<StoreSettingsView>();
        services.AddTransient<UserSettingsView>();
        services.AddTransient<RoleSettingsView>();
        services.AddTransient<FinancialYearView>();
        services.AddTransient<StaffHubView>();
        services.AddTransient<CashAdvanceView>();
        services.AddTransient<CashBankView>();
        services.AddTransient<CashSessionView>();
        services.AddTransient<CashExchangeView>();
        services.AddTransient<PaymentCorrectionView>();
        services.AddTransient<OtherIncomeView>();
        services.AddTransient<POS.Client.Views.SaleRefund.SaleRefundView>();
        services.AddTransient<InventoryLossView>();
        services.AddTransient<StockAuditView>();
        services.AddTransient<BranchRequestView>();
        services.AddTransient<DeadStockView>();
        services.AddTransient<ExpenseView>();
        services.AddTransient<SalesReportView>();
        services.AddTransient<PurchaseReportView>();
        services.AddTransient<FranchiseReportView>();
        services.AddTransient<WarehouseSaleReportView>();
        services.AddTransient<ProfitReportView>();
        services.AddTransient<SalespersonReportView>();
        services.AddTransient<CustomerContactsReportView>();
        services.AddTransient<SaleReturnReportView>();
        services.AddTransient<SaleRefundReportView>();
        services.AddTransient<CreditReportView>();
        services.AddTransient<CreditStatementView>();
        services.AddTransient<ReorderAlertView>();
        services.AddTransient<PartyStatementView>();
        services.AddTransient<ProductSalesReportView>();
        services.AddTransient<ProductPurchaseReportView>();
        services.AddTransient<TransferReportView>();
        services.AddTransient<FranchiseAnalyticsReportView>();
        services.AddTransient<InventoryReportView>();
        services.AddTransient<DayBookReportView>();
        services.AddTransient<WhatsAppUsageView>();
        services.AddTransient<HelpWindow>();
        services.AddTransient<DeviceMonitorView>();
        services.AddTransient<Views.Calculator.CalculatorWindow>();
        services.AddTransient<AuditLogView>();
        services.AddTransient<GstReportView>();
        services.AddTransient<GstReconciliationView>();

        services.AddSingleton<IServiceProvider>(sp => sp);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AutomationCaptureHelper.Stop();
        // Best effort, after the windows are gone: at most two seconds.
        _serviceProvider?.GetService<DeviceHeartbeatService>()?.CloseAsync().Wait(DeviceMonitorConstants.FinalSignalTimeout);
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}

