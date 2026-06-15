using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class DashboardViewModel : BaseViewModel
{
    private readonly IInventoryService _inventoryService;
    private readonly INavigationService _navigationService;
    private readonly IProductService _productService;

    [ObservableProperty] private decimal _todaySales;
    [ObservableProperty] private decimal _todayPurchase;
    [ObservableProperty] private int _totalProducts;
    [ObservableProperty] private int _lowStockCount;
    [ObservableProperty] private decimal _totalReceivable;
    [ObservableProperty] private decimal _totalPayable;
    [ObservableProperty] private string _currentDate = DateTime.Now.ToString("dd MMMM yyyy");
    [ObservableProperty] private string _currentTime = DateTime.Now.ToString("hh:mm tt");

    public ObservableCollection<Product> Products { get; } = new();
    public ObservableCollection<StockItem> StockItems { get; } = new();
    public ObservableCollection<RecentSale> RecentSales { get; } = new();

    public DashboardViewModel(IInventoryService inventoryService, INavigationService navigationService, IProductService productService)
    {
        _inventoryService = inventoryService;
        _navigationService = navigationService;
        _productService = productService;

        StartClock();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        SetBusy(true, "Loading dashboard...");
        try
        {
            var stats = await _inventoryService.GetDashboardStatsAsync();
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

            var productPage = await _productService.GetAllAsync(page: 1, pageSize: 500);
            Products.Clear();
            foreach (var p in productPage.Items) Products.Add(p);
        }
        catch (Exception ex)
        {
            SetError($"Failed to load dashboard: {ex.Message}");
            LoadMockData();
        }
        finally
        {
            SetBusy(false);
        }
    }

    [RelayCommand]
    public void NewBill() => _navigationService.NavigateTo("Sales");

    [RelayCommand]
    public void OpenItemList() => _navigationService.NavigateTo("ItemList");

    [RelayCommand]
    public void OpenPurchase() => _navigationService.NavigateTo("Purchase");

    [RelayCommand]
    public void OpenReports() => _navigationService.NavigateTo("Reports");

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
            new Views.Products.BarcodePrintWindow(picker.SelectedProduct)
            {
                Owner = System.Windows.Application.Current.MainWindow
            }.ShowDialog();
        }
    }

    // Bulk labels: multi-product grid with per-row print quantity.
    [RelayCommand]
    public void OpenBulkBarcode()
    {
        new Views.Products.BulkBarcodeWindow(_productService)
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
            CurrentTime = DateTime.Now.ToString("hh:mm tt");
            CurrentDate = DateTime.Now.ToString("dd MMMM yyyy");
        };
        timer.Start();
    }
}
