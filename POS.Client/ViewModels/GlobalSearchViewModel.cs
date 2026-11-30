using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Header quick-search box. Debounces the typed query, cancels the superseded request, ignores
/// stale responses and exposes one flat, section-ordered result list (the view groups it by
/// <see cref="GlobalSearchResultItem.SectionLabel"/>). Selecting a row raises
/// <see cref="ResultActivated"/>; navigation itself is owned by <see cref="MainViewModel"/>.
/// Errors never surface to the user (the header must not be blocked) — they are traced only.
/// </summary>
public partial class GlobalSearchViewModel : ObservableObject
{
    private readonly IGlobalSearchService _service;
    private CancellationTokenSource? _searchCts;

    public ObservableCollection<GlobalSearchResultItem> Results { get; } = new();

    [ObservableProperty] private string _query = string.Empty;
    [ObservableProperty] private GlobalSearchResultItem? _selectedResult;
    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private bool _hasSearched;

    public string Placeholder => GlobalSearchConstants.Placeholder;
    public string SearchingText => GlobalSearchConstants.SearchingText;
    public string NoMatchesText => GlobalSearchConstants.NoMatchesText;

    /// <summary>True while the box has text (shows the clear button).</summary>
    public bool HasQuery => Query.Length > 0;

    /// <summary>True when a finished search returned nothing (drives the "No matches" row).</summary>
    public bool ShowNoMatches => HasSearched && !IsSearching && Results.Count == 0;

    /// <summary>Raised when the user opens a result (click or Enter); the box is already cleared.</summary>
    public event EventHandler<GlobalSearchResultItem>? ResultActivated;

    public GlobalSearchViewModel(IGlobalSearchService service)
    {
        _service = service;
    }

    partial void OnIsSearchingChanged(bool value) => OnPropertyChanged(nameof(ShowNoMatches));
    partial void OnHasSearchedChanged(bool value) => OnPropertyChanged(nameof(ShowNoMatches));

    partial void OnQueryChanged(string value)
    {
        OnPropertyChanged(nameof(HasQuery));

        // Every keystroke supersedes whatever was in flight.
        _searchCts?.Cancel();

        var q = value?.Trim() ?? string.Empty;
        if (q.Length < GlobalSearchConstants.MinQueryLength)
        {
            ResetResults();
            return;
        }

        var cts = new CancellationTokenSource();
        _searchCts = cts;
        IsOpen = true;
        IsSearching = true;
        _ = RunSearchAsync(q, cts);
    }

    private async Task RunSearchAsync(string q, CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(GlobalSearchConstants.DebounceMs, cts.Token);
            var response = await _service.SearchAsync(q, GlobalSearchConstants.LimitPerSection, cts.Token);

            // Stale guard: a newer keystroke (or a clear) replaced this request while it was in flight.
            if (cts.IsCancellationRequested || !ReferenceEquals(_searchCts, cts)) return;

            Results.Clear();
            foreach (var item in GlobalSearchResultItem.Flatten(response)) Results.Add(item);
            SelectedResult = Results.FirstOrDefault();
            HasSearched = true;
            IsSearching = false;
            IsOpen = true;
            OnPropertyChanged(nameof(ShowNoMatches));
        }
        catch (OperationCanceledException)
        {
            // superseded by a newer keystroke — the newer request owns the state
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GlobalSearch] '{q}' failed: {ex.Message}");
            if (ReferenceEquals(_searchCts, cts))
            {
                Results.Clear();
                IsSearching = false;
                HasSearched = false;
                IsOpen = false;
            }
        }
    }

    private void ResetResults()
    {
        Results.Clear();
        SelectedResult = null;
        IsSearching = false;
        HasSearched = false;
        IsOpen = false;
        OnPropertyChanged(nameof(ShowNoMatches));
    }

    /// <summary>Re-shows the previous results when the box regains focus.</summary>
    public void ReopenIfHasResults()
    {
        if (Query.Trim().Length >= GlobalSearchConstants.MinQueryLength && (HasSearched || IsSearching))
            IsOpen = true;
    }

    /// <summary>Moves the highlight through the flat result list (+1 down, -1 up), clamped at the ends.</summary>
    public void MoveSelection(int delta)
    {
        if (Results.Count == 0) return;
        if (!IsOpen) { IsOpen = true; return; }

        var index = SelectedResult is null ? -1 : Results.IndexOf(SelectedResult);
        SelectedResult = Results[Math.Clamp(index + delta, 0, Results.Count - 1)];
    }

    [RelayCommand]
    public void Close() => IsOpen = false;

    /// <summary>Enter: opens the highlighted row, or the first one if none is highlighted.</summary>
    public void ActivateSelected()
    {
        // While a (re)search is pending the list still holds the previous query's rows.
        if (!IsOpen || IsSearching) return;
        var item = SelectedResult ?? Results.FirstOrDefault();
        if (item != null) OpenResult(item);
    }

    [RelayCommand]
    public void OpenResult(GlobalSearchResultItem? item)
    {
        if (item is null) return;

        // Clear first: empties the box and closes the popup before the target screen loads.
        _searchCts?.Cancel();
        Query = string.Empty;
        ResetResults();

        ResultActivated?.Invoke(this, item);
    }
}
