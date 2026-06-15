using System.Windows;
using System.Windows.Input;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Dashboard;
using POS.Client.Views.Inventory;
using POS.Client.Views.Parties;
using POS.Client.Views.Products;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;
using POS.Client.Views.Transfers;

namespace POS.Client.Views;

public partial class MainWindow : Window
{
    private readonly INavigationService _navigationService;
    private readonly IServiceProvider _serviceProvider;
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel, INavigationService navigationService, IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _navigationService = navigationService;
        _serviceProvider = serviceProvider;
        DataContext = viewModel;

        _navigationService.NavigationChanged += OnNavigationChanged;
        NavigateTo("Dashboard");

        SetupKeyBindings();
    }

    private void OnNavigationChanged(object? sender, string viewName) => NavigateTo(viewName);

    private void NavigateTo(string viewName)
    {
        MainContent.Content = viewName switch
        {
            "Dashboard" => _serviceProvider.GetService(typeof(DashboardView)),
            "Sales"     => _serviceProvider.GetService(typeof(SalesView)),
            "Purchase"  => _serviceProvider.GetService(typeof(PurchaseView)),
            "PurchaseReturn" => _serviceProvider.GetService(typeof(PurchaseReturnView)),
            "SaleReturn" => _serviceProvider.GetService(typeof(SaleReturnView)),
            "Inventory" => _serviceProvider.GetService(typeof(InventoryView)),
            "TransferStock" => _serviceProvider.GetService(typeof(TransferStockView)),
            "Products"  => _serviceProvider.GetService(typeof(ProductView)),
            "ItemList"  => _serviceProvider.GetService(typeof(ProductView)),
            "Users"     => _serviceProvider.GetService(typeof(PartyView)),
            "Parties"   => _serviceProvider.GetService(typeof(PartyView)),
            _ => _serviceProvider.GetService(typeof(DashboardView))
        };
    }

    private void ClosePOS_Click(object sender, RoutedEventArgs e) => Close();

    private void SetupKeyBindings()
    {
        PreviewKeyDown += (_, e) =>
        {
            bool onDashboard = MainContent.Content is DashboardView;

            switch (e.Key)
            {
                case Key.F2:
                    // Views that handle F2 as Save via their own OnPreviewKeyDown must not be hijacked
                    // by the global "new sale" shortcut (PreviewKeyDown tunnels parent-first).
                    if (MainContent.Content is not SalesView
                        && MainContent.Content is not PurchaseView
                        && MainContent.Content is not PurchaseReturnView
                        && MainContent.Content is not SaleReturnView
                        && MainContent.Content is not ProductView
                        && MainContent.Content is not PartyView
                        && MainContent.Content is not TransferStockView)
                    {
                        _navigationService.NavigateTo("Sales");
                        e.Handled = true;
                    }
                    break;
                case Key.F9:
                    _navigationService.NavigateTo("Inventory");
                    e.Handled = true;
                    break;
                case Key.F10:
                    _navigationService.NavigateTo("Reports");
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
                    _navigationService.NavigateTo("Payments");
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
