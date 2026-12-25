using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Inventory;

public partial class InventoryView : UserControl
{
    private readonly InventoryViewModel _viewModel;

    public InventoryView(InventoryViewModel viewModel, IPermissionService permissions)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        // Reader bursts land in the search box (list screen: only a detected scan is redirected).
        POS.Client.Helpers.BarcodeScanCapture.Attach(this, SearchBox, () => !viewModel.IsBusy, burstOnly: true);


        if (!permissions.IsSuperAdmin)
        {
            ColWholesale.Visibility = Visibility.Collapsed;
            ColHistory.Visibility = Visibility.Collapsed;
        }

        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Enter && SearchBox.IsKeyboardFocusWithin)
        {
            _viewModel.SearchCommand.Execute(null);
            e.Handled = true;
        }
    }
}
