using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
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
    [NotifyPropertyChangedFor(nameof(HasSelected), nameof(SelectedHasReceipts), nameof(SelectedHasNoReceipts))]
    private TGroup? _selected;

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

    /// <summary>Replace the rows with a fresh report, keeping the selected group when it is still present.</summary>
    public void Apply(FranchiseAccountTotals totals, IEnumerable<TGroup> groups)
    {
        var previousKey = Selected?.GroupKey;
        Error = string.Empty;
        Totals = totals;
        Groups.Clear();
        foreach (var group in groups) Groups.Add(group);
        Reselect(previousKey);
    }

    /// <summary>Show <paramref name="message"/> inline and clear the rows.</summary>
    public void Fail(string message)
    {
        var previousKey = Selected?.GroupKey;
        Error = message;
        Totals = new FranchiseAccountTotals();
        Groups.Clear();
        Reselect(previousKey);
    }

    private void Reselect(string? previousKey)
    {
        Selected = previousKey == null ? null : Groups.FirstOrDefault(g => g.GroupKey == previousKey);
        OnPropertyChanged(nameof(ShowNoGroups));
    }
}
