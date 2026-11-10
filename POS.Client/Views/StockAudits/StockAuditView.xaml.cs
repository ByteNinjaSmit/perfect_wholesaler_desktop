using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.StockAudits;

public partial class StockAuditView : UserControl
{
    private readonly StockAuditViewModel _viewModel;

    public StockAuditView(StockAuditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => _viewModel.ViewAuditCommand.Execute(null);
}
