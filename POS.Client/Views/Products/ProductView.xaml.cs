using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Products;

public partial class ProductView : UserControl
{
    private readonly ProductViewModel _viewModel;

    public ProductView(ProductViewModel viewModel, IPermissionService permissions)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        if (!permissions.IsSuperAdmin)
            ColWholesale.Visibility = Visibility.Collapsed;

        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2)
        {
            _viewModel.SaveProductCommand.Execute(null);
            e.Handled = true;
        }
    }
}
