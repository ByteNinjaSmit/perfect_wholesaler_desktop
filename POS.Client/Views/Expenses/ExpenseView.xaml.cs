using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.ViewModels;

namespace POS.Client.Views.Expenses;

public partial class ExpenseView : UserControl
{
    private readonly ExpenseViewModel _viewModel;

    public ExpenseView(ExpenseViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    // Double-click a row → open its ledger (entries + settlements).
    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is DataGrid { SelectedItem: ExpenseAccount account }
            && _viewModel.OpenAccountCommand.CanExecute(account))
        {
            _viewModel.OpenAccountCommand.Execute(account);
        }
    }
}
