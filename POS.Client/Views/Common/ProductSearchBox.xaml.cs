using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>Search-result row shown in the picker list.</summary>
internal sealed record ProductChoice(Product Product)
{
    public string Display => string.IsNullOrWhiteSpace(Product.Barcode)
        ? Product.Name : $"{Product.Name}   ·   {Product.Barcode}";
}

public partial class ProductSearchBox : UserControl
{
    /// <summary>Set by the hosting window before the control is used.</summary>
    public IProductService? ProductService { get; set; }

    /// <summary>A product was scanned or chosen.</summary>
    public event Action<Product>? ProductPicked;

    public ProductSearchBox()
    {
        InitializeComponent();
        // USB reader chars always land in the scan / search box.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, SearchBox);
        Loaded += (_, _) => SearchBox.Focus();
    }

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await RunSearchAsync();
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await RunSearchAsync();

    private async Task RunSearchAsync()
    {
        var query = SearchBox.Text.Trim();
        if (query.Length == 0 || ProductService == null) return;

        try
        {
            var results = await ProductService.SearchAsync(query);
            if (results.Count == 0)
            {
                ResultsPanel.Visibility = Visibility.Collapsed;
                DialogService.Info($"No product found for \"{query}\".", "Search");
                return;
            }

            // Exact barcode hit (scanner) or a single match → add straight away.
            var pick = POS.Client.Helpers.ProductScanResolver.PickExactOrSingle(results, query, p => p.Barcode);
            if (pick != null)
            {
                Pick(pick);
                return;
            }

            ResultsList.ItemsSource = results.Select(p => new ProductChoice(p)).ToList();
            ResultsList.SelectedIndex = 0;
            ResultsPanel.Visibility = Visibility.Visible;
            ResultsList.Focus();
        }
        catch (Exception ex)
        {
            DialogService.Error(ex.Message, "Product search");
        }
    }

    private void ResultsList_DoubleClick(object sender, MouseButtonEventArgs e) => PickSelected();

    private void ResultsList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; PickSelected(); }
        else if (e.Key == Key.Escape) { ResultsPanel.Visibility = Visibility.Collapsed; SearchBox.Focus(); }
    }

    private void PickSelected()
    {
        if (ResultsList.SelectedItem is ProductChoice choice) Pick(choice.Product);
    }

    private void Pick(Product product)
    {
        ProductPicked?.Invoke(product);
        ResultsPanel.Visibility = Visibility.Collapsed;
        SearchBox.Clear();
        SearchBox.Focus();
    }
}
