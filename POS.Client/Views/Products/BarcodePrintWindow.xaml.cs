using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Products;

public partial class BarcodePrintWindow : Window
{
    private readonly Product _product;
    private readonly UserInfo? _user;
    private readonly IStoreService? _storeService;
    private readonly bool _isSuperAdmin;
    private string _resolvedPrintName = BarcodeLabelPrinter.DefaultBusinessName;
    private int _qty = 1;

    public BarcodePrintWindow(Product product, UserInfo? user = null, IStoreService? storeService = null)
    {
        InitializeComponent();
        _product = product;
        _user = user;
        _storeService = storeService;
        _isSuperAdmin = string.Equals(user?.Role, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase);

        SetupPrintName();
        LoadProductDetails();

        if (_isSuperAdmin && _storeService != null)
            Loaded += async (_, _) => await LoadStoreOptionsAsync();
    }

    private void SetupPrintName()
    {
        PnlPrintName.Visibility = Visibility.Visible;

        // Business Name always first
        CmbPrintName.Items.Add(new ComboBoxItem
        {
            Content = $"Business Name ({BarcodeLabelPrinter.DefaultBusinessName})",
            Tag = BarcodeLabelPrinter.DefaultBusinessName
        });

        if (!_isSuperAdmin && !string.IsNullOrWhiteSpace(_user?.StoreName))
        {
            CmbPrintName.Items.Add(new ComboBoxItem
            {
                Content = $"Store Name ({_user.StoreName})",
                Tag = _user.StoreName
            });
        }
        // Super admin store names are loaded async in LoadStoreOptionsAsync

        CmbPrintName.SelectedIndex = 0;
        _resolvedPrintName = BarcodeLabelPrinter.DefaultBusinessName;
        TxtPreviewBusiness.Text = _resolvedPrintName;
    }

    private async Task LoadStoreOptionsAsync()
    {
        try
        {
            var stores = await _storeService!.GetAllAsync();
            foreach (var store in stores.Where(s => s.IsActive && !string.IsNullOrWhiteSpace(s.Name)))
            {
                CmbPrintName.Items.Add(new ComboBoxItem
                {
                    Content = $"Store: {store.Name}",
                    Tag = store.Name
                });
            }
        }
        catch { /* silent — user can still print with business name */ }
    }

    private void CmbPrintName_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbPrintName.SelectedItem is ComboBoxItem item && item.Tag is string name)
        {
            _resolvedPrintName = name;
            if (TxtPreviewBusiness != null)
                TxtPreviewBusiness.Text = _resolvedPrintName;
        }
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
        if (TxtTotalLabels == null) return;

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

        if (BarcodeLabelPrinter.Print(new[] { label }, size, _resolvedPrintName))
            Close();
    }
}
