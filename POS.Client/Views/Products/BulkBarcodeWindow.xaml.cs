using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using POS.Client.Helpers;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Products;

/// <summary>
/// Bulk / single barcode printing: search products, set a print quantity per row,
/// pick a label size, and print all labels at once. Backed by <see cref="BarcodeLabelPrinter"/>.
/// </summary>
public partial class BulkBarcodeWindow : Window
{
    private readonly IProductService _productService;
    private readonly ObservableCollection<BarcodeRowItem> _rows = new();
    private readonly ICollectionView _view;

    public BulkBarcodeWindow(IProductService productService)
    {
        InitializeComponent();
        _productService = productService;

        CmbLabelSize.ItemsSource = BarcodeLabelPrinter.LabelSizes;
        CmbLabelSize.SelectedIndex = 0;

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
            {
                var row = new BarcodeRowItem(product);
                row.PropertyChanged += Row_PropertyChanged;
                _rows.Add(row);
            }
            _view.Refresh();
            UpdateTotal();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to load products: {ex.Message}",
                "Barcode", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BarcodeRowItem.Quantity))
            UpdateTotal();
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

    private void UpdateTotal()
    {
        if (TxtTotalLabels == null) return;
        var total = _rows.Sum(r => r.Quantity > 0 ? r.Quantity : 0);
        TxtTotalLabels.Text = $"Total Labels: {total}";
    }

    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        GridProducts.CommitEdit(DataGridEditingUnit.Row, true);
        foreach (var row in _rows) row.Quantity = 0;
        UpdateTotal();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        GridProducts.CommitEdit(DataGridEditingUnit.Row, true);

        if (CmbLabelSize.SelectedItem is not BarcodeLabelSize size) return;

        var labels = _rows.Where(r => r.Quantity > 0).Select(r => r.ToLabelItem());
        if (BarcodeLabelPrinter.Print(labels, size))
            Close();
    }
}
