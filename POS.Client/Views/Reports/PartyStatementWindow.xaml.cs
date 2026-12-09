using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>
/// Hosts the regular Party Statement screen in its own window, pre-loaded for one party / period
/// (Purchase Report ▸ Supplier Accounts ▸ View). The view-model and view are the ones the Reports menu uses.
/// </summary>
public partial class PartyStatementWindow : Window
{
    public PartyStatementWindow(PartyStatementViewModel vm, string title)
    {
        InitializeComponent();
        Title = title;
        Content = new PartyStatementView(vm);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !e.Handled && Keyboard.FocusedElement is not System.Windows.Controls.TextBox) Close(); };
    }
}
