using System.Windows;
using System.Windows.Controls;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

/// <summary>Staff ▸ Staff Settlement: payable / credit per staff, Pay opens the settlement dialog.</summary>
public partial class StaffSettlementView : UserControl
{
    private readonly StaffSettlementViewModel _vm;

    public StaffSettlementView(StaffSettlementViewModel vm, IStaffSettlementService service, ICashBankService cashBank)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.PayRequested += staff =>
        {
            var dlg = new StaffSettlementWindow(service, cashBank, staff) { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true;
        };

        _vm.ReceiveRequested += staff =>
        {
            var dlg = new StaffSettlementWindow(service, cashBank, staff, receiveMode: true) { Owner = Window.GetWindow(this) };
            return dlg.ShowDialog() == true;
        };

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null)) await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
