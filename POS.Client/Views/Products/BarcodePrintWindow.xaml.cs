using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Products;

public partial class BarcodePrintWindow : Window
{
    private readonly Product _product;
    private int _qty = 1;

    public BarcodePrintWindow(Product product)
    {
        InitializeComponent();
        _product = product;
        LoadProductDetails();
    }

    private decimal DisplayPrice => _product.RetailRate > 0 ? _product.RetailRate : _product.Mrp;

    private void LoadProductDetails()
    {
        TxtProductName.Text = _product.Name;
        TxtBarcode.Text = string.IsNullOrEmpty(_product.Barcode) ? "N/A" : _product.Barcode;
        TxtPreviewName.Text = _product.Name;
        TxtPreviewPrice.Text = DisplayPrice > 0 ? $"₹{DisplayPrice:0.00}" : "";

        try
        {
            ImgBarcode.Source = BarcodeLabelPrinter.GenerateBarcodeImage(_product.Barcode);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to generate barcode image: {ex.Message}");
        }
    }

    private void BtnDec_Click(object sender, RoutedEventArgs e)
    {
        if (_qty > 1)
        {
            _qty--;
            TxtQty.Text = _qty.ToString();
        }
    }

    private void BtnInc_Click(object sender, RoutedEventArgs e)
    {
        _qty++;
        TxtQty.Text = _qty.ToString();
    }

    private void TxtQty_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (TxtTotalLabels == null) return; // Prevent issue during initialization

        if (int.TryParse(TxtQty.Text, out int parsedQty) && parsedQty > 0)
        {
            _qty = parsedQty;
            TxtTotalLabels.Text = $"Total Labels: {_qty}";
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        if (_qty <= 0) return;

        var size = BarcodeLabelPrinter.LabelSizes[Math.Max(0, CmbLabelSize.SelectedIndex)];
        var label = new BarcodeLabelItem
        {
            Name = _product.Name,
            Barcode = _product.Barcode,
            PriceText = TxtPreviewPrice.Text,
            Quantity = _qty
        };

        if (BarcodeLabelPrinter.Print(new[] { label }, size))
            Close();
    }
}
