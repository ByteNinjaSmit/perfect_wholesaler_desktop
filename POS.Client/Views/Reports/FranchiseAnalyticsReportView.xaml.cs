using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class FranchiseAnalyticsReportView : UserControl
{
    private readonly FranchiseAnalyticsReportViewModel _vm;

    public FranchiseAnalyticsReportView(FranchiseAnalyticsReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.BranchStatementRequested += statement =>
            new BranchStatementWindow(statement) { Owner = Window.GetWindow(this) }.Show();

        // Receive a payment from a franchise; refresh the grid (Received / Outstanding / payments) after it settles.
        _vm.ReceiveBranchRequested += branchReceive =>
        {
            var settled = false;
            branchReceive.Settled += () => settled = true;
            new BranchReceiveWindow(branchReceive) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled) _ = _vm.RefreshAsync();
        };

        _vm.PrintPreviewRequested += job =>
            new Common.PrintPreviewWindow(job) { Owner = Window.GetWindow(this) }.ShowDialog();
        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
