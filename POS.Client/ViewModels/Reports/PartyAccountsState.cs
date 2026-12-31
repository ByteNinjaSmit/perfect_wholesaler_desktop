using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// The left side of Party Statement: the accounts of one kind, searched while typing, filtered, sorted and paged by
/// the server. Only the newest request may fill the list.
/// </summary>
public sealed partial class PartyAccountsState : ObservableObject
{
    private static readonly TimeSpan SearchPause = TimeSpan.FromMilliseconds(300);

    private readonly IPartyLedgerService _ledger;
    private readonly Debouncer _typing = new(SearchPause);
    private int _request;
    private int _page = 1;
    private bool _quiet;

    public string Kind { get; private set; } = PartyStatementConstants.KindCustomer;
    public ObservableCollection<PartyAccountRow> Rows { get; } = new();
    public CreditListState ListState { get; }

    public IReadOnlyList<CreditChip> FilterChips { get; } = new[]
    {
        new CreditChip("All", PartyStatementConstants.FilterAll),
        new CreditChip("With balance", PartyStatementConstants.FilterDue),
        new CreditChip("Advance", PartyStatementConstants.FilterAdvance),
    };

    public IReadOnlyList<FilterOption> SortOptions { get; } = new FilterOption[]
    {
        new("By name", PartyStatementConstants.SortName),
        new("Biggest balance", PartyStatementConstants.SortBalance),
        new("Latest entry", PartyStatementConstants.SortRecent),
    };

    [ObservableProperty] private FilterOption _selectedSort;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private PartyAccountRow? _selected;

    // ── Footer: the whole kind ─────────────────────────────────
    [ObservableProperty] private string _countText = string.Empty;
    [ObservableProperty] private string _dueCaption = string.Empty;
    [ObservableProperty] private string _dueText = string.Empty;
    [ObservableProperty] private string _advanceText = string.Empty;
    [ObservableProperty] private string _note = string.Empty;
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty] private string _moreText = string.Empty;

    /// <summary>The account whose ledger is open: kept highlighted across reloads.</summary>
    public string? OpenPartyId { get; set; }

    /// <summary>The user picked an account.</summary>
    public event Action<PartyAccountRow>? Chosen;

    public PartyAccountsState(IPartyLedgerService ledger)
    {
        _ledger = ledger;
        _selectedSort = SortOptions[0];
        FilterChips[0].IsActive = true;
        ListState = new CreditListState(new AsyncRelayCommand(LoadAsync));
    }

    private string Filter => FilterChips.First(c => c.IsActive).Value;
    private string Noun => Kind == PartyStatementConstants.KindSupplier ? "suppliers" : "customers";

    /// <summary>Switch between customers and suppliers: the old kind leaves the screen at once.</summary>
    public void Reset(string kind)
    {
        _typing.Cancel();
        _request++;
        Kind = kind;
        OpenPartyId = null;
        _quiet = true;
        SearchText = string.Empty;
        Selected = null;
        _quiet = false;
        Rows.Clear();
        ClearFooter();
    }

    partial void OnSearchTextChanged(string value)
    {
        if (!_quiet) _ = _typing.RunAsync(LoadAsync);
    }

    partial void OnSelectedSortChanged(FilterOption value)
    {
        if (!_quiet) _ = LoadAsync();
    }

    partial void OnSelectedChanged(PartyAccountRow? value)
    {
        if (!_quiet && value != null) Chosen?.Invoke(value);
    }

    [RelayCommand]
    private Task SelectFilterAsync(CreditChip? chip)
    {
        if (chip == null || chip.IsActive) return Task.CompletedTask;
        foreach (var c in FilterChips) c.IsActive = c == chip;
        return LoadAsync();
    }

    /// <summary>Enter in the search box: no waiting for the typing pause.</summary>
    [RelayCommand]
    private Task SearchNowAsync() => LoadAsync();

    public async Task LoadAsync()
    {
        _typing.Cancel();
        var request = ++_request;
        ListState.Start();
        PartyAccountPage data;
        try { data = await _ledger.GetAccountsAsync(Query(1)); }
        catch (Exception ex)
        {
            if (request != _request) return;
            Rows.Clear();
            ClearFooter();
            ListState.Failed(ex.Message);
            return;
        }
        if (request != _request) return;

        _page = 1;
        _quiet = true;
        Rows.Clear();
        foreach (var row in data.Rows) Rows.Add(row);
        _quiet = false;
        ShowOpen();
        ShowFooter(data);
        ListState.Loaded(Rows.Count, SearchText.Trim().Length > 0 || Filter != PartyStatementConstants.FilterAll
            ? $"No {Noun} match." : $"No {Noun} yet.");
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (!HasMore) return;
        var request = ++_request;
        HasMore = false;
        MoreText = "Loading…";
        PartyAccountPage data;
        try { data = await _ledger.GetAccountsAsync(Query(_page + 1)); }
        catch (Exception ex)
        {
            if (request != _request) return;
            MoreText = $"Could not load more. {ex.Message} Try again";
            HasMore = true;
            return;
        }
        if (request != _request) return;

        _page++;
        foreach (var row in data.Rows) Rows.Add(row);
        ShowOpen();
        ShowFooter(data);
    }

    /// <summary>Highlights a row without opening it again.</summary>
    public void ShowOpen()
    {
        _quiet = true;
        Selected = Rows.FirstOrDefault(r => r.PartyId == OpenPartyId);
        _quiet = false;
    }

    /// <summary>A deep-linked account that is not on the first page is put on top.</summary>
    public PartyAccountRow Include(PartyAccountRow wanted)
    {
        var found = Rows.FirstOrDefault(r => r.PartyId == wanted.PartyId)
                    ?? (string.IsNullOrWhiteSpace(wanted.Mobile) ? null : Rows.FirstOrDefault(r => r.Mobile == wanted.Mobile));
        if (found != null) return found;
        Rows.Insert(0, wanted);
        ListState.Loaded(Rows.Count, string.Empty);
        return wanted;
    }

    private PartyAccountQuery Query(int page) =>
        new(Kind, SearchText.Trim(), Filter, SelectedSort.Value, page, PartyStatementConstants.AccountPageSize);

    private void ShowFooter(PartyAccountPage data)
    {
        var s = data.Summary;
        var supplier = Kind == PartyStatementConstants.KindSupplier;
        CountText = data.Total == s.Count ? $"{s.Count} {Noun}" : $"{data.Total} of {s.Count} {Noun}";
        DueCaption = $"{(supplier ? "To pay" : "To receive")} ({s.DueCount})";
        DueText = SessionMoney.Full(s.Due);
        AdvanceText = s.Advance > 0m ? $"Advance {SessionMoney.Full(s.Advance)}" : string.Empty;
        Note = !data.IsFromOlderServer ? string.Empty
            : supplier ? "The server needs an update for the full account list."
            : "The server needs an update: only customers who owe money are listed.";
        HasMore = data.Page < data.TotalPages;
        MoreText = HasMore ? $"Show more ({data.Total - Rows.Count} left)" : string.Empty;
    }

    private void ClearFooter()
    {
        CountText = DueCaption = DueText = AdvanceText = Note = MoreText = string.Empty;
        HasMore = false;
    }
}
