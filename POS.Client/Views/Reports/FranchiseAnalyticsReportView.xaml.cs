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
        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
