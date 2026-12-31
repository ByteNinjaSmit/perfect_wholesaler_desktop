using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff.Tabs;

/// <summary>Money History tab. The hub sets the DataContext.</summary>
public partial class StaffMoneyTab : UserControl
{
    public StaffMoneyTab()
    {
        InitializeComponent();
        KeyDown += async (_, e) =>
        {
            if (e.Key != Key.F5 || DataContext is not StaffMoneyTabViewModel vm) return;
            e.Handled = true;
            await vm.RefreshAsync();
        };
    }
}
