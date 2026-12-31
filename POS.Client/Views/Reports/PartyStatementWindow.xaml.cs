using System.Windows;
using System.Windows.Input;
using POS.Client.Services;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

/// <summary>
/// Hosts the regular Party Statement screen in its own window, opened on one party / period
/// (Credit Statement, Purchase Report ▸ Supplier Accounts ▸ View). View and view-model are those of the Reports menu.
/// </summary>
public partial class PartyStatementWindow : Window
{
    public PartyStatementWindow(PartyStatementViewModel vm, string title, IMessageDialogService messages)
    {
        InitializeComponent();
        Title = title;
        Content = new PartyStatementView(vm, messages);
        // Bubbled, so an open drop-down or a search box with text takes Esc first.
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        // A return screen opened behind this window: get out of the way.
        vm.NavigatedAway += Close;
    }
}
