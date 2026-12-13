using System.Windows;
using POS.Client.ViewModels.OpeningStock;

namespace POS.Client.Views.OpeningStock;

/// <summary>Posted opening stock entries with their lines and cancel action.</summary>
public partial class OpeningStockEntriesWindow : Window
{
    public OpeningStockEntriesWindow(OpeningStockListViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }
}
