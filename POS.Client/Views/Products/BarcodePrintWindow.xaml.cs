using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Models.Labels;
using POS.Client.Services.Interfaces;
using POS.Client.Services.Labels;
using POS.Client.Views.Labels;

namespace POS.Client.Views.Products;

public partial class BarcodePrintWindow : Window
{
    private readonly Product _product;
    private readonly UserInfo? _user;
    private readonly IStoreService? _storeService;
    private readonly ILabelTemplateStore _templateStore;
    private readonly IPermissionService? _permissions;
    private readonly IProductService? _productService;
    private readonly bool _isSuperAdmin;
    private string _resolvedPrintName = BarcodeLabelPrinter.DefaultBusinessName;
    private int _qty = 1;

    public LabelTemplate? SelectedTemplate => CmbLabelSize?.SelectedItem as LabelTemplate;

    public BarcodePrintWindow(
        Product product,
        UserInfo? user = null,
        IStoreService? storeService = null,
        ILabelTemplateStore? templateStore = null,
        IPermissionService? permissions = null,
        IProductService? productService = null)
    {
        InitializeComponent();
        _product = product;
        _user = user;
        _storeService = storeService;
        _templateStore = templateStore
            ?? (App.ServiceProvider?.GetService(typeof(ILabelTemplateStore)) as ILabelTemplateStore)
            ?? new LabelTemplateStore();
        _permissions = permissions
            ?? (App.ServiceProvider?.GetService(typeof(IPermissionService)) as IPermissionService);
        _productService = productService
            ?? (App.ServiceProvider?.GetService(typeof(IProductService)) as IProductService);
        _isSuperAdmin = string.Equals(user?.Role, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase);

        if (LabelPricePolicy.CanHidePrice(_permissions))
            ChkHidePrice.Visibility = Visibility.Visible;
        else
            BtnEditTemplates.Visibility = Visibility.Collapsed;

        SetupPrintName();
        LoadTemplates();
        LoadProductDetails();

        if (_isSuperAdmin && _storeService != null)
            Loaded += async (_, _) => await LoadStoreOptionsAsync();
    }

    private void LoadTemplates()
    {
        var templates = LabelPricePolicy.AllowedTemplates(_templateStore.GetAll(), _permissions);
        CmbLabelSize.ItemsSource = templates;

        var lastId = _templateStore.GetLastUsedTemplateId(LabelDesignerConstants.ScreenSinglePrint);
        var selected = templates.FirstOrDefault(t => t.Id == lastId)
            ?? templates.FirstOrDefault(t => t.IsDefault)
            ?? templates.FirstOrDefault();

        CmbLabelSize.SelectedItem = selected;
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
            UpdatePreview();
        }
    }

    private BarcodeLabelItem BuildLabel() => BarcodeLabelItem.FromProduct(
        _product, _qty, LabelPricePolicy.EffectiveHide(ChkHidePrice.IsChecked == true, _permissions));

    private void LoadProductDetails()
    {
        TxtProductName.Text = _product.Name;
        TxtBarcode.Text = string.IsNullOrEmpty(_product.Barcode) ? "N/A" : _product.Barcode;
        TxtRetailMissing.Text = LabelPricePolicy.RetailMissingHint;
        TxtRetailMissing.Visibility = LabelPricePolicy.RetailOnly(_product.RetailRate) == null
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdatePreview();
    }

    private void CmbLabelSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (CmbLabelSize?.SelectedItem is LabelTemplate template && PreviewContainer != null)
        {
            PreviewContainer.Content = LabelRenderer.Build(template, BuildLabel(), _resolvedPrintName);
        }
    }

    private void ChkHidePrice_Changed(object sender, RoutedEventArgs e) => UpdatePreview();

    private void BtnEditTemplates_Click(object sender, RoutedEventArgs e)
    {
        if (!LabelPricePolicy.CanHidePrice(_permissions)) return;
        var permissions = _permissions ?? (App.ServiceProvider?.GetService(typeof(IPermissionService)) as IPermissionService);
        if (permissions == null) return;

        var designer = new LabelDesignerWindow(_templateStore, permissions, _productService)
        {
            Owner = this
        };
        designer.ShowDialog();
        LoadTemplates();
        UpdatePreview();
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
            UpdatePreview();
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        if (_qty <= 0) return;

        if (CmbLabelSize.SelectedItem is not LabelTemplate template)
        {
            MessageBox.Show("Please select a label template.", "Barcode", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _templateStore.SetLastUsedTemplateId(LabelDesignerConstants.ScreenSinglePrint, template.Id);

        if (BarcodeLabelPrinter.Print(new[] { BuildLabel() }, template, _resolvedPrintName))
            Close();
    }
}
