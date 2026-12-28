using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>Store filter of a list screen: head office picks a store (or all), store users are pinned to theirs.</summary>
public sealed partial class StoreScopeState : ObservableObject
{
    private readonly IStoreService _stores;
    private readonly IAuthService _auth;
    private bool _initialized;

    public StoreScopeState(IStoreService stores, IAuthService auth)
    {
        _stores = stores;
        _auth = auth;
    }

    [ObservableProperty] private bool _isSuperAdmin;
    [ObservableProperty] private string _scopeLabel = string.Empty;
    [ObservableProperty] private Store? _selectedStore;

    public ObservableCollection<Store> Stores { get; } = new();

    /// <summary>Raised when the user picks another store (not while the list is being filled).</summary>
    public event EventHandler? StoreChanged;

    public async Task InitAsync()
    {
        if (_initialized) return;
        var user = _auth.CurrentUser;
        IsSuperAdmin = user != null && string.IsNullOrEmpty(user.StoreId);

        if (IsSuperAdmin)
        {
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = ListFilterConstants.AllStoresLabel });
            try { foreach (var store in await _stores.GetAllAsync()) Stores.Add(store); }
            catch (Exception ex) { DialogService.Warning($"Failed to load stores: {ex.Message}"); }
            SelectedStore = Stores[0];
        }
        else
        {
            ScopeLabel = string.IsNullOrWhiteSpace(user?.StoreName) ? "My Store" : user!.StoreName!;
        }
        _initialized = true;
    }

    /// <summary>Store id to filter by; null = all stores (head office only).</summary>
    public string? StoreId
    {
        get
        {
            if (!IsSuperAdmin) return _auth.CurrentUser?.StoreId;
            return string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;
        }
    }

    public string Name => IsSuperAdmin ? SelectedStore?.Name ?? ListFilterConstants.AllStoresLabel : ScopeLabel;

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (_initialized) StoreChanged?.Invoke(this, EventArgs.Empty);
    }
}
