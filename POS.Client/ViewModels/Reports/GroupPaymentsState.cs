using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// State of the "every payment received from the selected group" list under the accounts grid (Franchise branch).
/// Loaded lazily when a group is selected: the newest selection always wins (a slow older response is ignored),
/// results are cached per group until <see cref="ClearCache"/> (called by Refresh / Apply), and the footer
/// count / total always equal the rows shown. Composition: owned by <c>BillAccountsState&lt;T&gt;</c>.
/// </summary>
public sealed partial class GroupPaymentsState : ObservableObject
{
    public const string SelectHint = "Select a branch to see its payments.";
    public const string LoadingHint = "Loading payments…";
    public const string NoPaymentsMessage = "No payments yet";
    public const string LoadFailedPrefix = "Could not load payments: ";

    private readonly Func<string, Task<IReadOnlyList<FranchiseBranchPayment>>> _fetch;
    private readonly Dictionary<string, IReadOnlyList<FranchiseBranchPayment>> _cache = new();
    private string? _currentKey;
    private int _generation;

    /// <param name="fetch">Loads every payment of a group key (the service call; filters / FY captured by the caller).</param>
    public GroupPaymentsState(Func<string, Task<IReadOnlyList<FranchiseBranchPayment>>> fetch) => _fetch = fetch;

    /// <summary>Payments of the selected group, newest first.</summary>
    public ObservableCollection<FranchiseBranchPayment> Rows { get; } = new();

    [ObservableProperty] private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = SelectHint;

    [ObservableProperty] private int _count;
    [ObservableProperty] private decimal _total;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    /// <summary>The most recent load (awaitable for tests / callers that need to wait).</summary>
    public Task LastLoad { get; private set; } = Task.CompletedTask;

    /// <summary>Show the payments of <paramref name="groupKey"/> (null/empty clears back to the hint).</summary>
    public Task LoadAsync(string? groupKey) => LastLoad = LoadCoreAsync(groupKey);

    /// <summary>Drop the cache (Refresh / Apply / FY change); the next selection of a group fetches again.</summary>
    public void ClearCache() => _cache.Clear();

    private async Task LoadCoreAsync(string? groupKey)
    {
        var generation = ++_generation;
        _currentKey = string.IsNullOrEmpty(groupKey) ? null : groupKey;

        if (_currentKey == null)
        {
            Show(Array.Empty<FranchiseBranchPayment>(), SelectHint);
            IsLoading = false;
            return;
        }

        if (_cache.TryGetValue(_currentKey, out var cached))
        {
            Show(cached, cached.Count == 0 ? NoPaymentsMessage : string.Empty);
            IsLoading = false;
            return;
        }

        Show(Array.Empty<FranchiseBranchPayment>(), LoadingHint);
        IsLoading = true;
        try
        {
            var loaded = await _fetch(_currentKey);
            if (generation != _generation) return; // a newer selection / refresh superseded this response

            var ordered = loaded
                .OrderByDescending(p => p.Date)
                .ThenByDescending(p => p.BillNo, StringComparer.Ordinal)
                .ToList();
            _cache[_currentKey] = ordered;
            Show(ordered, ordered.Count == 0 ? NoPaymentsMessage : string.Empty);
        }
        catch (Exception ex)
        {
            if (generation == _generation) Show(Array.Empty<FranchiseBranchPayment>(), LoadFailedPrefix + ex.Message);
        }
        finally
        {
            if (generation == _generation) IsLoading = false;
        }
    }

    private void Show(IReadOnlyList<FranchiseBranchPayment> payments, string message)
    {
        Rows.Clear();
        foreach (var payment in payments) Rows.Add(payment);
        Count = payments.Count;
        Total = payments.Sum(p => p.Amount);
        Message = message;
    }
}
