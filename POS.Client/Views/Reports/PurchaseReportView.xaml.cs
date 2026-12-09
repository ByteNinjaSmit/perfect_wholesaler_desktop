using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Purchase;

namespace POS.Client.Views.Reports;

public partial class PurchaseReportView : UserControl
{
    private readonly PurchaseReportViewModel _vm;

    public PurchaseReportView(PurchaseReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.ViewPurchaseRequested += invoice =>
        {
            var win = new PurchaseViewWindow(invoice) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        };

        _vm.PrintPurchaseRequested += printData =>
        {
            var win = new PurchaseInvoicePrintWindow(printData, autoPrint: false, reportPreview: true) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        };

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
