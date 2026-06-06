using System.Windows;
using System.Windows.Input;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.Views.Dashboard;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;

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
            "Sales" => _serviceProvider.GetService(typeof(SalesView)),
            "Purchase" => _serviceProvider.GetService(typeof(PurchaseView)),
            _ => _serviceProvider.GetService(typeof(DashboardView))
        };
    }

    private void ClosePOS_Click(object sender, RoutedEventArgs e) => Close();

    private void SetupKeyBindings()
    {
        PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.F2:
                    _navigationService.NavigateTo("Sales");
                    e.Handled = true;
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
            }
        };
    }
}
