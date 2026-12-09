using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Models;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// State of the accounts tab (Franchise "Branch Accounts", Warehouse "Customer Accounts"): the grouped rows,
/// grand totals, the selected group and an inline error. A failed accounts call is reported inline and never
/// breaks the bills list. Shared by both sale-list view models (composition).
/// </summary>
public sealed partial class BillAccountsState<TGroup> : ObservableObject where TGroup : AccountGroupRow
{
    public ObservableCollection<TGroup> Groups { get; } = new();

    /// <summary>Grand totals of the report (cash / bank / UPI received also feed the stats strip).</summary>
    [ObservableProperty] private FranchiseAccountTotals _totals = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected), nameof(SelectedHasReceipts), nameof(SelectedHasNoReceipts),
        nameof(ShowAccountsGrid), nameof(ShowNoReceipts))]
    private TGroup? _selected;

    /// <summary>
    /// Optional "every payment of the selected group" list (Franchise branches). Null keeps the pane as the plain
    /// accounts breakdown (Warehouse customers). Set once through <see cref="UsePayments"/>.
    /// </summary>
    public GroupPaymentsState? Payments { get; private set; }

    /// <summary>True when the pane offers the Payments | By Account switch.</summary>
    public bool HasPaymentsFeed => Payments != null;

    /// <summary>With a payments feed: false = Payments list (default), true = By Account breakdown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPaymentsList), nameof(ShowAccountsView), nameof(ShowAccountsGrid), nameof(ShowNoReceipts))]
    private bool _showByAccount;

    public bool ShowPaymentsList => HasPaymentsFeed && !ShowByAccount;
    public bool ShowAccountsView => !ShowPaymentsList;
    public bool ShowAccountsGrid => ShowAccountsView && SelectedHasReceipts;
    public bool ShowNoReceipts => ShowAccountsView && SelectedHasNoReceipts;

    /// <summary>Non-empty when the accounts call failed; shown inline.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowNoGroups))]
    private string _error = string.Empty;

    public bool HasSelected => Selected != null;
    public bool SelectedHasReceipts => Selected?.HasReceipts == true;
    public bool SelectedHasNoReceipts => Selected != null && !Selected.HasReceipts;
    public bool HasError => !string.IsNullOrEmpty(Error);

    /// <summary>True when the call succeeded but no group matched the filters.</summary>
    public bool ShowNoGroups => Groups.Count == 0 && !HasError;

    /// <summary>Attach the payments list; it follows the selected group from now on.</summary>
    public void UsePayments(GroupPaymentsState payments)
    {
        Payments = payments;
        OnPropertyChanged(nameof(Payments));
        OnPropertyChanged(nameof(HasPaymentsFeed));
        OnPropertyChanged(nameof(ShowPaymentsList));
        OnPropertyChanged(nameof(ShowAccountsView));
        OnPropertyChanged(nameof(ShowAccountsGrid));
        OnPropertyChanged(nameof(ShowNoReceipts));
        _ = payments.LoadAsync(Selected?.GroupKey);
    }

    partial void OnSelectedChanged(TGroup? value) => _ = Payments?.LoadAsync(value?.GroupKey);

    [RelayCommand] private void ShowPaymentsTab() => ShowByAccount = false;
    [RelayCommand] private void ShowByAccountTab() => ShowByAccount = true;

    /// <summary>Replace the rows with a fresh report, keeping the selected group when it is still present.</summary>
    public void Apply(FranchiseAccountTotals totals, IEnumerable<TGroup> groups)
    {
        var previousKey = Selected?.GroupKey;
        Error = string.Empty;
        Totals = totals;
        Groups.Clear();
        foreach (var group in groups) Groups.Add(group);
        Payments?.ClearCache();
        var before = Selected;
        Reselect(previousKey);
        ReloadPaymentsIfSelectionKept(before);
    }

    /// <summary>Show <paramref name="message"/> inline and clear the rows.</summary>
    public void Fail(string message)
    {
        var previousKey = Selected?.GroupKey;
        Error = message;
        Totals = new FranchiseAccountTotals();
        Groups.Clear();
        Payments?.ClearCache();
        var before = Selected;
        Reselect(previousKey);
        ReloadPaymentsIfSelectionKept(before);
    }

    /// <summary>A reselect to the very same instance raises no change event, yet the cache was dropped: reload explicitly.</summary>
    private void ReloadPaymentsIfSelectionKept(TGroup? before)
    {
        if (Payments != null && before != null && ReferenceEquals(before, Selected)) _ = Payments.LoadAsync(Selected?.GroupKey);
    }

    private void Reselect(string? previousKey)
    {
        Selected = previousKey == null ? null : Groups.FirstOrDefault(g => g.GroupKey == previousKey);
        OnPropertyChanged(nameof(ShowNoGroups));
    }
}
