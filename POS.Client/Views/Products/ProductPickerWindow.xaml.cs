using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Products;

/// <summary>
/// Single-product chooser for "Barcode Print". Search + pick one product;
/// the selected <see cref="Product"/> is exposed via <see cref="SelectedProduct"/>
/// when the dialog returns true.
/// </summary>
public partial class ProductPickerWindow : Window
{
    private readonly IProductService _productService;
    private readonly ObservableCollection<BarcodeRowItem> _rows = new();
    private readonly ICollectionView _view;

    public Product? SelectedProduct { get; private set; }

    public ProductPickerWindow(IProductService productService)
    {
        InitializeComponent();
        // USB reader chars always land in the product search box.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, TxtSearch);
        _productService = productService;

        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = FilterRow;
        GridProducts.ItemsSource = _view;

        Loaded += async (_, _) => await LoadProductsAsync();
    }

    private async Task LoadProductsAsync()
    {
        try
        {
            var page = await _productService.GetAllAsync(page: 1, pageSize: 1000);
            foreach (var product in page.Items)
                _rows.Add(new BarcodeRowItem(product));
            _view.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to load products: {ex.Message}",
                "Barcode", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool FilterRow(object obj)
    {
        if (obj is not BarcodeRowItem row) return false;
        var term = TxtSearch.Text?.Trim();
        if (string.IsNullOrEmpty(term)) return true;

        return row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => _view.Refresh();

    private void GridProducts_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Confirm();

    private void BtnSelect_Click(object sender, RoutedEventArgs e) => Confirm();

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Confirm()
    {
        if (GridProducts.SelectedItem is not BarcodeRowItem row)
        {
            MessageBox.Show("Select a product first.", "Barcode",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SelectedProduct = row.Product;
        DialogResult = true;
        Close();
    }
}
