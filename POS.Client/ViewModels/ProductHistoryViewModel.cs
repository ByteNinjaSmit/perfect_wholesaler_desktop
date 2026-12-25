using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>Right-hand panel with one stock item's timeline (stock in / out and price changes).</summary>
public partial class ProductHistoryViewModel : ObservableObject
{
    private readonly IInventoryService _inventory;

    private InventoryItem? _item;
    private string? _storeId;
    private bool _warehouse;
    private int _page;
    private int _request;   // replies of an older request (another item, or a closed panel) are dropped

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _error = string.Empty;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _subtitle = string.Empty;

    public ProductHistoryViewModel(IInventoryService inventory) => _inventory = inventory;

    public ObservableCollection<ProductHistoryEntry> Entries { get; } = new();

    /// <summary>Opens the panel for <paramref name="item"/> at the location the stock list shows.</summary>
    public Task OpenAsync(InventoryItem item, string? storeId, bool warehouse, string locationName)
    {
        _item = item;
        _storeId = storeId;
        _warehouse = warehouse;
        Title = item.ProductName;
        Subtitle = string.Join("  ·  ", new[] { item.Barcode, locationName, $"In stock: {item.Quantity:0.###} {item.Unit}".TrimEnd() }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        IsOpen = true;
        return ReloadAsync();
    }

    [RelayCommand]
    private void Close()
    {
        _request++;
        IsLoading = false;
        IsOpen = false;
    }

    [RelayCommand]
    private Task ReloadAsync()
    {
        Entries.Clear();
        _page = 0;
        HasMore = false;
        return LoadPageAsync();
    }

    [RelayCommand]
    private Task LoadMoreAsync() => IsLoading ? Task.CompletedTask : LoadPageAsync();

    private async Task LoadPageAsync()
    {
        if (_item?.Product == null) return;
        var request = ++_request;
        IsLoading = true;
        IsEmpty = false;
        Error = string.Empty;
        try
        {
            var result = await _inventory.GetProductHistoryAsync(
                _item.Product.Id, _storeId, _warehouse, _page + 1, ProductHistoryConstants.PageSize);
            if (request != _request) return;

            _page++;
            // A movement posted between two pages shifts the rows: never show one twice.
            var known = Entries.Select(e => e.Id).ToHashSet();
            foreach (var entry in result.Items.Where(e => known.Add(e.Id))) Entries.Add(entry);
            HasMore = _page < result.TotalPages;
            IsEmpty = Entries.Count == 0;
        }
        catch (Exception ex)
        {
            if (request == _request) Error = $"Could not load the history: {ex.Message}";
        }
        finally
        {
            if (request == _request) IsLoading = false;
        }
    }
}
