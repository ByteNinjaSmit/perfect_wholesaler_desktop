using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class GstReportView : UserControl
{
    public GstReportView(GstReportViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.InitAsync();
    }
}
