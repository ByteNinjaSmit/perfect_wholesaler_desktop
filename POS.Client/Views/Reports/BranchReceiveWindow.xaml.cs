using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>
/// "Receive from branch" dialog (Franchise Sale List ▸ Branch Accounts). Closes with <c>DialogResult = true</c> after a
/// receipt was saved; F2 saves, Esc cancels. The receive form itself is the shared <c>SettlementPanel</c>.
/// </summary>
public partial class BranchReceiveWindow : Window
{
    private readonly BranchReceiveViewModel _vm;

    public BranchReceiveWindow(BranchReceiveViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Title = vm.WindowTitle;
        vm.Settled += () => DialogResult = true;
        Loaded += async (_, _) => await vm.LoadAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        else if (e.Key == Key.F2 && _vm.Settlement != null)
        {
            // Commit the amount being typed, then save if the form is valid.
            if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            if (_vm.Settlement.ReceiveCommand.CanExecute(null)) _vm.Settlement.ReceiveCommand.Execute(null);
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
