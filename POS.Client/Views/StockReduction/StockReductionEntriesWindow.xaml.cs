using System.Windows;
using POS.Client.ViewModels.StockReduction;

namespace POS.Client.Views.StockReduction;

/// <summary>Posted stock reduction entries with their lines and cancel action.</summary>
public partial class StockReductionEntriesWindow : Window
{
    public StockReductionEntriesWindow(StockReductionListViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
