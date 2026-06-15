using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Auth;

namespace POS.Client.ViewModels;

public partial class MainViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly IAuthService _authService;
    private readonly IServiceProvider _serviceProvider;

    [ObservableProperty] private string _currentView = "Dashboard";
    [ObservableProperty] private string _firmName = "Perfect Wholesaler";
    [ObservableProperty] private string _currentUser = "Admin";
    [ObservableProperty] private string _currentTime = DateTime.Now.ToString("hh:mm tt");
    [ObservableProperty] private string _currentDate = DateTime.Now.ToString("dd-MMM-yyyy");

    public MainViewModel(INavigationService navigationService, IAuthService authService, IServiceProvider serviceProvider)
    {
        _navigationService = navigationService;
        _authService = authService;
        _serviceProvider = serviceProvider;
        _navigationService.NavigationChanged += (_, view) => CurrentView = view;

        if (authService.CurrentUser != null)
            CurrentUser = authService.CurrentUser.FullName.Length > 0
                ? authService.CurrentUser.FullName
                : authService.CurrentUser.Email;

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            CurrentTime = DateTime.Now.ToString("hh:mm tt");
            CurrentDate = DateTime.Now.ToString("dd-MMM-yyyy");
        };
        timer.Start();
    }

    [RelayCommand] public void NavigateToDashboard() => _navigationService.NavigateTo("Dashboard");
    [RelayCommand] public void NavigateToSales() => _navigationService.NavigateTo("Sales");
    [RelayCommand] public void NavigateToPurchase() => _navigationService.NavigateTo("Purchase");
    [RelayCommand] public void NavigateToPurchaseReturn() => _navigationService.NavigateTo("PurchaseReturn");
    [RelayCommand] public void NavigateToSaleReturn() => _navigationService.NavigateTo("SaleReturn");
    [RelayCommand] public void NavigateToInventory() => _navigationService.NavigateTo("Inventory");
    [RelayCommand] public void NavigateToParties() => _navigationService.NavigateTo("Parties");
    [RelayCommand] public void NavigateToReports() => _navigationService.NavigateTo("Reports");
    [RelayCommand] public void NavigateToSettings() => _navigationService.NavigateTo("Settings");

    [RelayCommand]
    public void OpenBarcode()
    {
        var productService = (IProductService)_serviceProvider.GetService(typeof(IProductService))!;
        var window = new Views.Products.BulkBarcodeWindow(productService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        window.ShowDialog();
    }

    // Called when the session expires mid-use — same path as a manual logout,
    // but invoked by the auth layer rather than the user clicking "Logout".
    public void ForceReLogin() => Logout();

    [RelayCommand]
    public void Logout()
    {
        _authService.Logout();

        var loginWindow = (LoginWindow)_serviceProvider.GetService(typeof(LoginWindow))!;
        var result = loginWindow.ShowDialog();

        if (result == true)
        {
            if (_authService.CurrentUser != null)
                CurrentUser = _authService.CurrentUser.FullName.Length > 0
                    ? _authService.CurrentUser.FullName
                    : _authService.CurrentUser.Email;
            _navigationService.NavigateTo("Dashboard");
        }
        else
        {
            System.Windows.Application.Current.Shutdown();
        }
    }
}
