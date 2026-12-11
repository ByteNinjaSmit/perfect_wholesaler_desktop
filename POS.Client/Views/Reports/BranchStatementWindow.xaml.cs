using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>Branch statement (receivable ledger) of Branch Accounts; all logic lives in <see cref="BranchStatementViewModel"/>.</summary>
public partial class BranchStatementWindow : Window
{
    private readonly BranchStatementViewModel _vm;

    public BranchStatementWindow(BranchStatementViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Review first; the preview's Print button does the printing.
        _vm.PrintPreviewRequested += job =>
            new Common.PrintPreviewWindow(job) { Owner = this }.ShowDialog();

        _vm.EditOpeningBalance = current =>
        {
            var dialog = new BranchOpeningBalanceDialog(_vm.BranchName, current) { Owner = this };
            return dialog.ShowDialog() == true ? dialog.Result : null;
        };

        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        Loaded += async (_, _) => await _vm.LoadAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
