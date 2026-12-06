using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>One scanned/searched product with the quantity the user typed.</summary>
public partial class ProductLine : ObservableObject
{
    public string ProductId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Amount))]
    private decimal _qty = 1;

    // ── Refund mode only (ShowRefundColumns): price per unit, reason code and what happens to the goods ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Amount))]
    private decimal _rate;

    [ObservableProperty] private string _reasonCode = SaleRefundEnums.ReasonOther;
    [ObservableProperty] private string _disposition = SaleRefundEnums.DispositionRestock;

    /// <summary>Qty × price (the money refunded for this line).</summary>
    public decimal Amount => decimal.Round(Qty * Rate, 2);

    // The reason decides the default fate of the goods; the operator can still change it.
    partial void OnReasonCodeChanged(string value) => Disposition = SaleRefundEnums.DefaultDisposition(value);
}

/// <summary>Search-result row shown in the picker list.</summary>
internal sealed record ProductChoice(Product Product)
{
    public string Display => string.IsNullOrWhiteSpace(Product.Barcode)
        ? Product.Name : $"{Product.Name}   ·   {Product.Barcode}";
}

public partial class ProductQtyLinesControl : UserControl
{
    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(
        nameof(Lines), typeof(ObservableCollection<ProductLine>), typeof(ProductQtyLinesControl),
        new PropertyMetadata(null));

    public ObservableCollection<ProductLine> Lines
    {
        get => (ObservableCollection<ProductLine>)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    /// <summary>Shows price / amount / reason / disposition columns (sale refund without a bill).</summary>
    public bool ShowRefundColumns
    {
        get => PriceColumn.Visibility == Visibility.Visible;
        set => ApplyRefundColumns(value);
    }

    private void ApplyRefundColumns(bool show)
    {
        var v = show ? Visibility.Visible : Visibility.Collapsed;
        PriceColumn.Visibility = v;
        AmountColumn.Visibility = v;
        ReasonColumn.Visibility = v;
        DispositionColumn.Visibility = v;
        BarcodeColumn.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Set by the hosting window before the control is used.</summary>
    public IProductService? ProductService { get; set; }

    public ProductQtyLinesControl()
    {
        Lines = new ObservableCollection<ProductLine>();
        InitializeComponent();
        ApplyRefundColumns(false);
        // USB reader chars always land in the scan / search box (Branch Request, Inventory Loss).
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
                AddProduct(pick);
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
        if (ResultsList.SelectedItem is ProductChoice choice) AddProduct(choice.Product);
    }

    /// <summary>Adds the product, or bumps the quantity when it is already on the sheet.</summary>
    private void AddProduct(Product p)
    {
        var existing = Lines.FirstOrDefault(l => l.ProductId == p.Id);
        if (existing != null) existing.Qty += 1;
        else Lines.Add(new ProductLine { ProductId = p.Id, Name = p.Name, Barcode = p.Barcode, Unit = p.Unit, Rate = p.RetailRate });

        ResultsPanel.Visibility = Visibility.Collapsed;
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProductLine line) Lines.Remove(line);
    }

    /// <summary>Commits an in-progress cell edit so a just-typed quantity is not lost on Save.</summary>
    public void CommitEdits()
    {
        LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }
}
