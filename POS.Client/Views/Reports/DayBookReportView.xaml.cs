using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class DayBookReportView : UserControl
{
    private readonly DayBookReportViewModel _vm;

    public DayBookReportView(DayBookReportViewModel vm)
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
