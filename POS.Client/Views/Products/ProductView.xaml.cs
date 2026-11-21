using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Products;

public partial class ProductView : UserControl
{
    private readonly ProductViewModel _viewModel;
    private readonly bool _canManageProducts;

    public ProductView(ProductViewModel viewModel, IPermissionService permissions)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        if (!permissions.IsSuperAdmin)
            ColWholesale.Visibility = Visibility.Collapsed;

        // View-only roles (no create/update on Products) get the list full-width;
        // the creation/edit form is removed entirely.
        _canManageProducts = permissions.CanCreate(AppModules.Products)
                             || permissions.CanUpdate(AppModules.Products);
        if (!_canManageProducts)
        {
            FormPanel.Visibility = Visibility.Collapsed;
            FormColumn.Width = new GridLength(0);
        }

        // Reader bursts: into the form's Barcode field while the user works in the form,
        // otherwise into the list search. Only a detected scan is ever redirected.
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, BarcodeFormBox, () => FormPanel.IsKeyboardFocusWithin, burstOnly: true);
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, SearchBox, () => !FormPanel.IsKeyboardFocusWithin, burstOnly: true);

        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2 && _canManageProducts)
        {
            _viewModel.SaveProductCommand.Execute(null);
            e.Handled = true;
        }
    }
}
