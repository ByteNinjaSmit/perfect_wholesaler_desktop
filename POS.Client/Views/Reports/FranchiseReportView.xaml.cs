using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.FranchiseSales;

namespace POS.Client.Views.Reports;

public partial class FranchiseReportView : UserControl
{
    private readonly FranchiseReportViewModel _vm;

    public FranchiseReportView(FranchiseReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Reuse the existing read-only franchise-sale viewer.
        _vm.ViewFranchiseRequested += (detail, warehouseName, storeName) =>
        {
            var win = new FranchiseSaleViewWindow(detail, warehouseName, storeName)
            {
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
        };

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
