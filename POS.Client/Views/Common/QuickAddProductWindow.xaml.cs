using System.Globalization;
using System.Windows;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>
/// Reusable quick-create product modal. Wired to every "Add New" entry button
/// so a missing item can be created inline without leaving the billing screen.
/// On success exposes <see cref="CreatedProduct"/> (with server id) and returns
/// DialogResult = true.
/// </summary>
public partial class QuickAddProductWindow : Window
{
    private readonly IProductService _productService;
    private bool _saving;

    /// <summary>The product created by the server (null until a successful save).</summary>
    public Product? CreatedProduct { get; private set; }

    public QuickAddProductWindow(IProductService productService)
    {
        InitializeComponent();
        _productService = productService;

        Loaded += async (_, _) =>
        {
            NameBox.Focus();
            await LoadCategoriesAsync();
        };
    }

    private async Task LoadCategoriesAsync()
    {
        try
        {
            var categories = await _productService.GetCategoriesAsync();
            // Leading blank option keeps category optional.
            var list = new List<Category> { new() { Id = string.Empty, Name = "— None —" } };
            list.AddRange(categories);
            CategoryCombo.ItemsSource = list;
            CategoryCombo.SelectedIndex = 0;
        }
        catch { /* category list is optional — ignore load failures */ }
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_saving) return;

        var name = NameBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            ShowError("Product name is required.");
            NameBox.Focus();
            return;
        }

        if (!TryParseNonNegative(GstBox.Text, out var gst))        { ShowError("GST % must be a valid number (0 or more).");  GstBox.Focus();       return; }
        if (!TryParseNonNegative(MrpBox.Text, out var mrp))        { ShowError("MRP must be a valid number (0 or more).");    MrpBox.Focus();       return; }
        if (!TryParseNonNegative(RetailBox.Text, out var retail))  { ShowError("Retail rate must be a valid number.");        RetailBox.Focus();    return; }
        if (!TryParseNonNegative(WholesaleBox.Text, out var whole)){ ShowError("Wholesale rate must be a valid number.");     WholesaleBox.Focus(); return; }

        var product = new Product
        {
            Name          = name,
            Barcode       = BarcodeBox.Text?.Trim() ?? string.Empty,
            Unit          = string.IsNullOrWhiteSpace(UnitBox.Text) ? "Pcs" : UnitBox.Text.Trim(),
            HsnCode       = HsnBox.Text?.Trim() ?? string.Empty,
            CategoryId    = (CategoryCombo.SelectedItem as Category)?.Id ?? string.Empty,
            GstPercent    = gst,
            Mrp           = mrp,
            RetailRate    = retail,
            WholesaleRate = whole,
            IsActive      = true,
        };

        _saving = true;
        SaveButton.IsEnabled = false;
        SaveButton.Content = "Saving…";
        try
        {
            var result = await _productService.CreateAsync(product);
            if (result.Success && result.Data != null)
            {
                CreatedProduct = result.Data;
                DialogResult = true;
                Close();
            }
            else
            {
                ShowError(string.IsNullOrWhiteSpace(result.Message) ? "Failed to create product." : result.Message);
            }
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _saving = false;
            SaveButton.IsEnabled = true;
            SaveButton.Content = "Save Product";
        }
    }

    private static bool TryParseNonNegative(string? text, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(text)) { value = 0; return true; }
        if (decimal.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.CurrentCulture, out value) && value >= 0)
            return true;
        value = 0;
        return false;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
