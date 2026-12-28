using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;

namespace POS.Client.ViewModels;

/// <summary>
/// Rows, paging and load state of one server list. A failed load shows its error (never an empty list), and a
/// reply that arrives after a newer request was started is ignored.
/// </summary>
public sealed partial class PagedListState<T> : ObservableObject
{
    public const int PageSize = 25;

    private readonly Func<int, int, Task<PagedResponse<T>>> _fetch;
    private int _latest;

    public PagedListState(Func<int, int, Task<PagedResponse<T>>> fetch) => _fetch = fetch;

    public ObservableCollection<T> Items { get; } = new();

    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    public void ResetPage() => CurrentPage = 1;

    public async Task ReloadAsync()
    {
        var request = ++_latest;
        var page = CurrentPage;
        IsLoading = true;
        IsEmpty = false;
        ErrorMessage = string.Empty;
        try
        {
            var result = await _fetch(page, PageSize);
            if (request != _latest) return;
            Show(result.Items, result.TotalCount, result.TotalPages);
            IsEmpty = Items.Count == 0;
        }
        catch (Exception ex)
        {
            if (request != _latest) return;
            Show(Enumerable.Empty<T>(), 0, 1);
            ErrorMessage = ex.Message;
        }
        finally
        {
            if (request == _latest) IsLoading = false;
        }
    }

    private void Show(IEnumerable<T> rows, int total, int pages)
    {
        Items.Clear();
        foreach (var row in rows) Items.Add(row);
        TotalCount = total;
        TotalPages = Math.Max(1, pages);
        HasNextPage = CurrentPage < TotalPages;
        HasPrevPage = CurrentPage > 1;
    }

    [RelayCommand]
    private Task RetryAsync() => ReloadAsync();

    [RelayCommand]
    private Task NextPageAsync()
    {
        if (!HasNextPage || IsLoading) return Task.CompletedTask;
        CurrentPage++;
        return ReloadAsync();
    }

    [RelayCommand]
    private Task PrevPageAsync()
    {
        if (!HasPrevPage || IsLoading) return Task.CompletedTask;
        CurrentPage--;
        return ReloadAsync();
    }
}
