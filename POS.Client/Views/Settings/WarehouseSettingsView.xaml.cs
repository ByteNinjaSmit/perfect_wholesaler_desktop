using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

public partial class WarehouseSettingsView : UserControl
{
    private readonly WarehouseSettingsViewModel _viewModel;

    public WarehouseSettingsView(WarehouseSettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2)
        {
            _viewModel.SaveCommand.Execute(null);
            e.Handled = true;
        }
    }
}
