using System.Windows.Controls;
using POS.Client.Helpers.BillDetail;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common.BillDetail;

namespace POS.Client.Views.Reports;

public partial class SaleRefundReportView : UserControl
{
    private readonly SaleRefundReportViewModel _vm;

    public SaleRefundReportView(SaleRefundReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Double-click / View → the shared read-only bill viewer.
        _vm.ViewRefundRequested += detail =>
            BillDetailWindow.ShowModal(SaleRefundBillDetailMapper.From(detail), this);

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
