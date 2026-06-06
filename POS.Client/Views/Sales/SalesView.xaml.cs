using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Sales;

public partial class SalesView : UserControl
{
    private readonly SalesViewModel _viewModel;

    public SalesView(SalesViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) =>
        {
            try { await viewModel.InitCommand.ExecuteAsync(null); } catch { }
            BarcodeBox.Focus();
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _viewModel.ResetBillCommand.Execute(null);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}
