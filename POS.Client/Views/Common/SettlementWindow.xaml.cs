using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Common;

/// <summary>
/// Stand-alone receive-payment window (e.g. franchise credit). Hosts the shared
/// <see cref="SettlementPanel"/>; closes with <c>DialogResult = true</c> after a successful receipt.
/// </summary>
public partial class SettlementWindow : Window
{
    public SettlementWindow(SaleSettlementViewModel settlement, string title)
    {
        InitializeComponent();
        Title = title;
        Panel.DataContext = settlement;
        settlement.Settled += () => DialogResult = true;
        Loaded += async (_, _) => await settlement.LoadAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        else if (e.Key == Key.F2 && TryRun(vm => vm.ReceiveCommand)) e.Handled = true;
        else if (e.Key == Key.F3 && TryRun(vm => vm.ReceiveAndPrintCommand)) e.Handled = true;
        base.OnPreviewKeyDown(e);
    }

    /// <summary>Commits the amount being typed, then runs the command if it can execute.</summary>
    private bool TryRun(Func<SaleSettlementViewModel, System.Windows.Input.ICommand> pick)
    {
        if (Panel.DataContext is not SaleSettlementViewModel vm) return false;
        if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        var command = pick(vm);
        if (!command.CanExecute(null)) return true;
        command.Execute(null);
        return true;
    }
}
