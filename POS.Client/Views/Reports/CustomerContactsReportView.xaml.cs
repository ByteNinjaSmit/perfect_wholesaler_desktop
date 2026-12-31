using System.Windows.Controls;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;

namespace POS.Client.Views.Reports;

public partial class CustomerContactsReportView : UserControl
{
    public CustomerContactsReportView(CustomerContactsReportViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        RefreshKey.Attach(this, vm.RefreshCommand);

        Loaded += async (_, _) =>
        {
            if (vm.InitCommand.CanExecute(null))
                await vm.InitCommand.ExecuteAsync(null);
        };
    }
}
