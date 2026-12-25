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
    /// <summary>Money captions: Franchise / Warehouse say Sales + Received; the supplier accounts say Purchases + Paid.</summary>
    public static readonly DependencyProperty SalesLabelProperty = DependencyProperty.Register(
        nameof(SalesLabel), typeof(string), typeof(AccountGroupsPanel),
        new PropertyMetadata("Sales", (d, e) => ((AccountGroupsPanel)d).SalesColumn.Header = e.NewValue));
    public static readonly DependencyProperty ReceivedLabelProperty = DependencyProperty.Register(
        nameof(ReceivedLabel), typeof(string), typeof(AccountGroupsPanel),
        new PropertyMetadata("Received", (d, e) => ((AccountGroupsPanel)d).ReceivedColumn.Header = e.NewValue));
    public static readonly DependencyProperty PersonLabelProperty = DependencyProperty.Register(
        nameof(PersonLabel), typeof(string), typeof(AccountGroupsPanel),
        new PropertyMetadata("Received By", (d, e) => ((AccountGroupsPanel)d).PersonColumn.Header = e.NewValue));
    /// <summary>Franchise Report: also show the retail Sales / Profit / Margin % columns (rows must expose RetailSales, Profit, MarginPct).</summary>
    public static readonly DependencyProperty ShowProfitProperty = DependencyProperty.Register(
        nameof(ShowProfit), typeof(bool), typeof(AccountGroupsPanel), new PropertyMetadata(false, (d, _) => ((AccountGroupsPanel)d).UpdateProfitColumns()));
    public bool ShowProfit { get => (bool)GetValue(ShowProfitProperty); set => SetValue(ShowProfitProperty, value); }

    /// <summary>Franchise Branch Accounts: also show the Old Balance column, total and selected-row figure.</summary>
    public static readonly DependencyProperty ShowOldBalanceProperty = DependencyProperty.Register(
        nameof(ShowOldBalance), typeof(bool), typeof(AccountGroupsPanel), new PropertyMetadata(false, (d, _) => ((AccountGroupsPanel)d).UpdateOldBalance()));
    public bool ShowOldBalance { get => (bool)GetValue(ShowOldBalanceProperty); set => SetValue(ShowOldBalanceProperty, value); }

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

    /// <summary>Row "View" action + the pane header "View Statement" button (optional; both hidden when unset).</summary>
    public static readonly DependencyProperty ViewCommandProperty = DependencyProperty.Register(
        nameof(ViewCommand), typeof(ICommand), typeof(AccountGroupsPanel),
        new PropertyMetadata(null, (d, _) => ((AccountGroupsPanel)d).UpdateActionsColumn()));
    public static readonly DependencyProperty ViewTextProperty = DependencyProperty.Register(
        nameof(ViewText), typeof(string), typeof(AccountGroupsPanel), new PropertyMetadata(ReportRowActions.ViewLabel));
    public static readonly DependencyProperty ReceiveTextProperty = DependencyProperty.Register(
        nameof(ReceiveText), typeof(string), typeof(AccountGroupsPanel), new PropertyMetadata(ReportRowActions.ReceiveLabel));

    /// <summary>One more row action (optional; hidden when unset or not permitted).</summary>
    public static readonly DependencyProperty ExtraCommandProperty = DependencyProperty.Register(
        nameof(ExtraCommand), typeof(ICommand), typeof(AccountGroupsPanel),
        new PropertyMetadata(null, (d, _) => ((AccountGroupsPanel)d).UpdateActionsColumn()));
    public static readonly DependencyProperty ExtraTextProperty = DependencyProperty.Register(
        nameof(ExtraText), typeof(string), typeof(AccountGroupsPanel), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty CanExtraProperty = DependencyProperty.Register(
        nameof(CanExtra), typeof(bool), typeof(AccountGroupsPanel),
        new PropertyMetadata(true, (d, _) => ((AccountGroupsPanel)d).UpdateActionsColumn()));

    public ICommand? ExtraCommand { get => (ICommand?)GetValue(ExtraCommandProperty); set => SetValue(ExtraCommandProperty, value); }
    public string ExtraText { get => (string)GetValue(ExtraTextProperty); set => SetValue(ExtraTextProperty, value); }
    public bool CanExtra { get => (bool)GetValue(CanExtraProperty); set => SetValue(CanExtraProperty, value); }

    public ICommand? ViewCommand { get => (ICommand?)GetValue(ViewCommandProperty); set => SetValue(ViewCommandProperty, value); }
    public string ViewText { get => (string)GetValue(ViewTextProperty); set => SetValue(ViewTextProperty, value); }
    public string ReceiveText { get => (string)GetValue(ReceiveTextProperty); set => SetValue(ReceiveTextProperty, value); }

    public ICommand? ReceiveCommand { get => (ICommand?)GetValue(ReceiveCommandProperty); set => SetValue(ReceiveCommandProperty, value); }
    public bool CanReceive { get => (bool)GetValue(CanReceiveProperty); set => SetValue(CanReceiveProperty, value); }

    public string SalesLabel { get => (string)GetValue(SalesLabelProperty); set => SetValue(SalesLabelProperty, value); }
    public string ReceivedLabel { get => (string)GetValue(ReceivedLabelProperty); set => SetValue(ReceivedLabelProperty, value); }
    public string PersonLabel { get => (string)GetValue(PersonLabelProperty); set => SetValue(PersonLabelProperty, value); }

    public string GroupHeader { get => (string)GetValue(GroupHeaderProperty); set => SetValue(GroupHeaderProperty, value); }
    public string EmptyMessage { get => (string)GetValue(EmptyMessageProperty); set => SetValue(EmptyMessageProperty, value); }
    public string SelectHint { get => (string)GetValue(SelectHintProperty); set => SetValue(SelectHintProperty, value); }

    public AccountGroupsPanel()
    {
        InitializeComponent();
        // DataGrid columns are not in the visual tree, so their header cannot bind to this control: set it here.
        GroupColumn.Header = GroupHeader;
        SalesColumn.Header = SalesLabel;
        ReceivedColumn.Header = ReceivedLabel;
        PersonColumn.Header = PersonLabel;
        UpdateActionsColumn();
    }

    private void UpdateProfitColumns()
    {
        if (RetailColumn == null) return; // property set during InitializeComponent
        var visibility = ShowProfit ? Visibility.Visible : Visibility.Collapsed;
        RetailColumn.Visibility = ProfitColumn.Visibility = MarginColumn.Visibility = visibility;
        // The profit report already shows these totals in its stats strip.
        if (TotalsBar != null) TotalsBar.Visibility = ShowProfit ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateOldBalance()
    {
        if (OldBalanceColumn == null || TotalsOldBalanceText == null || SelectedOldBalanceText == null) return; // property set during InitializeComponent
        var visibility = ShowOldBalance ? Visibility.Visible : Visibility.Collapsed;
        OldBalanceColumn.Visibility = TotalsOldBalanceText.Visibility = SelectedOldBalanceText.Visibility = visibility;
    }

    // Room for View + Receive, and for the optional third action beside them.
    private const double ActionsWidth = 190;
    private const double ActionsWidthWithExtra = 260;

    private void UpdateActionsColumn()
    {
        if (ActionsColumn == null || StatementButton == null) return; // property set during InitializeComponent
        ActionsColumn.Visibility = ViewCommand != null || (ReceiveCommand != null && CanReceive) || (ExtraCommand != null && CanExtra)
            ? Visibility.Visible : Visibility.Collapsed;
        ActionsColumn.MinWidth = ExtraCommand != null && CanExtra ? ActionsWidthWithExtra : ActionsWidth;
        StatementButton.Visibility = ViewCommand != null ? Visibility.Visible : Visibility.Collapsed;
    }
}
