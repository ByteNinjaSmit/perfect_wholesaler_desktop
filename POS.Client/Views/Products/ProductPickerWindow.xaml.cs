using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using POS.Client.Helpers;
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
    private const int InitialPageSize  = 200;   // shown before the user types anything
    private const int SearchDebounceMs = 250;

    private readonly IProductService _productService;
    private readonly ObservableCollection<BarcodeRowItem> _rows = new();
    private readonly DispatcherTimer _debounce;
    private int _searchToken;

    public Product? SelectedProduct { get; private set; }

    public ProductPickerWindow(IProductService productService)
    {
        InitializeComponent();
        // USB reader chars always land in the product search box.
        BarcodeScanCapture.Attach(this, TxtSearch);
        _productService = productService;

        GridProducts.ItemsSource = _rows;

        // One server search per typing/scan burst instead of filtering a truncated local list.
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(SearchDebounceMs) };
        _debounce.Tick += async (_, _) =>
        {
            _debounce.Stop();
            await RunSearchAsync(TxtSearch.Text?.Trim() ?? string.Empty);
        };

        Loaded += async (_, _) => await RunSearchAsync(string.Empty);
    }

    /// <summary>Loads rows for the term (first page when empty). Stale replies are dropped.</summary>
    private async Task<List<Product>?> RunSearchAsync(string term)
    {
        var token = ++_searchToken;
        try
        {
            var products = string.IsNullOrEmpty(term)
                ? (await _productService.GetAllAsync(page: 1, pageSize: InitialPageSize)).Items
                : await _productService.SearchAsync(term);
            if (token != _searchToken) return null;

            _rows.Clear();
            foreach (var product in products) _rows.Add(new BarcodeRowItem(product));
            return products;
        }
        catch (Exception ex)
        {
            if (token == _searchToken)
                MessageBox.Show($"Failed to load products: {ex.Message}",
                    "Barcode", MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        _debounce.Stop();
        _debounce.Start();
    }

    // Enter / scan: exact barcode (or a single match) is chosen straight away; several
    // non-exact matches just get listed with the first row selected for arrow/Enter picking.
    private async void TxtSearch_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        _debounce.Stop();

        var term = TxtSearch.Text?.Trim() ?? string.Empty;
        if (term.Length == 0) { if (GridProducts.SelectedItem != null) Confirm(); return; }

        try
        {
            // Exact endpoint first: a true exact match, never a ranked partial hit.
            var exact = await _productService.GetByBarcodeAsync(term);
            if (exact != null) { Accept(exact); return; }
        }
        catch { /* fall through to the normal search */ }

        var results = await RunSearchAsync(term);
        if (results == null) return;

        var pick = ProductScanResolver.PickExactOrSingle(results, term, p => p.Barcode);
        if (pick != null) { Accept(pick); return; }

        if (_rows.Count > 0)
        {
            GridProducts.SelectedIndex = 0;
            GridProducts.Focus();
        }
    }

    private void GridProducts_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        e.Handled = true;
        Confirm();
    }

    private void GridProducts_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Confirm();

    private void BtnSelect_Click(object sender, RoutedEventArgs e) => Confirm();

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Confirm()
    {
        if (GridProducts.SelectedItem is not BarcodeRowItem row || row.Product == null)
        {
            MessageBox.Show("Select a product first.", "Barcode",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Accept(row.Product);
    }

    private void Accept(Product product)
    {
        SelectedProduct = product;
        DialogResult = true;
        Close();
    }
}
