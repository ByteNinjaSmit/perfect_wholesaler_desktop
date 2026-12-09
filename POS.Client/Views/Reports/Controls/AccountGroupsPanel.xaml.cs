using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace POS.Client.Views.Reports.Controls;

/// <summary>
/// Accounts tab of a bill-list report. DataContext is a <c>BillAccountsState&lt;T&gt;</c>; only the captions
/// that differ per report (group column header, empty / select hints) are dependency properties.
/// </summary>
public partial class AccountGroupsPanel : UserControl
{
    public static readonly DependencyProperty GroupHeaderProperty = DependencyProperty.Register(
        nameof(GroupHeader), typeof(string), typeof(AccountGroupsPanel),
        new PropertyMetadata("Group", (d, e) => ((AccountGroupsPanel)d).GroupColumn.Header = e.NewValue));
    public static readonly DependencyProperty EmptyMessageProperty = DependencyProperty.Register(
        nameof(EmptyMessage), typeof(string), typeof(AccountGroupsPanel), new PropertyMetadata("No bills found for the selected filters."));
    public static readonly DependencyProperty SelectHintProperty = DependencyProperty.Register(
        nameof(SelectHint), typeof(string), typeof(AccountGroupsPanel), new PropertyMetadata("Select a row to see which accounts received its payments."));

    /// <summary>Row "Receive" action (optional). When unset or not permitted the Actions column is hidden.</summary>
    public static readonly DependencyProperty ReceiveCommandProperty = DependencyProperty.Register(
        nameof(ReceiveCommand), typeof(ICommand), typeof(AccountGroupsPanel),
        new PropertyMetadata(null, (d, _) => ((AccountGroupsPanel)d).UpdateActionsColumn()));
    public static readonly DependencyProperty CanReceiveProperty = DependencyProperty.Register(
        nameof(CanReceive), typeof(bool), typeof(AccountGroupsPanel),
        new PropertyMetadata(true, (d, _) => ((AccountGroupsPanel)d).UpdateActionsColumn()));

    public ICommand? ReceiveCommand { get => (ICommand?)GetValue(ReceiveCommandProperty); set => SetValue(ReceiveCommandProperty, value); }
    public bool CanReceive { get => (bool)GetValue(CanReceiveProperty); set => SetValue(CanReceiveProperty, value); }

    public string GroupHeader { get => (string)GetValue(GroupHeaderProperty); set => SetValue(GroupHeaderProperty, value); }
    public string EmptyMessage { get => (string)GetValue(EmptyMessageProperty); set => SetValue(EmptyMessageProperty, value); }
    public string SelectHint { get => (string)GetValue(SelectHintProperty); set => SetValue(SelectHintProperty, value); }

    public AccountGroupsPanel()
    {
        InitializeComponent();
        // DataGrid columns are not in the visual tree, so their header cannot bind to this control: set it here.
        GroupColumn.Header = GroupHeader;
        UpdateActionsColumn();
    }

    private void UpdateActionsColumn()
    {
        if (ActionsColumn == null) return; // property set during InitializeComponent
        ActionsColumn.Visibility = ReceiveCommand != null && CanReceive ? Visibility.Visible : Visibility.Collapsed;
    }
}
