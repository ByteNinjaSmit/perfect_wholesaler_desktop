using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.SaleRefund;

public partial class SaleRefundView : UserControl
{
    public SaleRefundView(SaleRefundViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
