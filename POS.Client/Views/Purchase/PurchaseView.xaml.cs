using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Purchase;

public partial class PurchaseView : UserControl
{
    private readonly PurchaseViewModel _viewModel;

    public PurchaseView(PurchaseViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) =>
        {
            await viewModel.InitCommand.ExecuteAsync(null);
            ProductSearchBox.Focus();
        };
    }
}
