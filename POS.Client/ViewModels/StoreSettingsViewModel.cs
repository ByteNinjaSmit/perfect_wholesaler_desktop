using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class StoreSettingsViewModel : BaseViewModel
{
    private readonly IStoreService _storeService;
    private readonly IUserService _userService;
    private readonly IPermissionService _permissions;

    private const int PageSize = 30;

    // ── Form ──────────────────────────────────────────────────────────
    [ObservableProperty] private string _editingId   = string.Empty;
    [ObservableProperty] private bool   _isEditing;
    [ObservableProperty] private string _name        = string.Empty;
    [ObservableProperty] private string _phone       = string.Empty;
    [ObservableProperty] private string _email       = string.Empty;
    [ObservableProperty] private string _state       = string.Empty;
    [ObservableProperty] private string _city        = string.Empty;
    [ObservableProperty] private string _pincode     = string.Empty;
    [ObservableProperty] private string _fullAddress = string.Empty;
    [ObservableProperty] private AppUser? _selectedManager;
    [ObservableProperty] private bool   _isFranchise;
    [ObservableProperty] private bool   _isActive    = true;

    // ── List / search / pagination ────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private int    _currentPage = 1;
    [ObservableProperty] private int    _totalPages  = 1;
    [ObservableProperty] private int    _totalCount;
    [ObservableProperty] private bool   _hasNextPage;
    [ObservableProperty] private bool   _hasPrevPage;

    public ObservableCollection<Store> Stores { get; } = new();
    public ObservableCollection<AppUser> Managers { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.Stores);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Stores);

    public StoreSettingsViewModel(IStoreService storeService, IUserService userService, IPermissionService permissions)
    {
        _storeService = storeService;
        _userService = userService;
        _permissions = permissions;
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadManagersAsync();
        await LoadStoresAsync();
    }

    private async Task LoadManagersAsync()
    {
        // Managers come from the user list; tolerate lack of users-read permission.
        try
        {
            var paged = await _userService.GetPagedAsync(1, 200, null, true);
            Managers.Clear();
            Managers.Add(new AppUser { Id = string.Empty, Name = "— None —" });
            foreach (var u in paged.Items) Managers.Add(u);
        }
        catch { /* manager dropdown optional */ }
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (IsEditing ? !CanUpdate : !CanCreate)
        {
            SetError("You don't have permission to save stores.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2)
        {
            SetError("Store name is required (min 2 characters).");
            return;
        }

        SetBusy(true, IsEditing ? "Updating store…" : "Creating store…");
        try
        {
            var request = BuildRequest();
            var result = IsEditing && !string.IsNullOrEmpty(EditingId)
                ? await _storeService.UpdateAsync(EditingId, request)
                : await _storeService.CreateAsync(request);

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "Store updated." : "Store created.");
                ClearForm();
                await LoadStoresAsync();
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public void EditStore(Store? store)
    {
        if (store == null) return;
        EditingId   = store.Id;
        IsEditing   = true;
        Name        = store.Name;
        Phone       = store.Contact?.Phone ?? string.Empty;
        Email       = store.Contact?.Email ?? string.Empty;
        State       = store.Address?.State ?? string.Empty;
        City        = store.Address?.City ?? string.Empty;
        Pincode     = store.Address?.Pincode ?? string.Empty;
        FullAddress = store.Address?.FullAddress ?? string.Empty;
        IsFranchise = store.IsFranchise;
        IsActive    = store.IsActive;
        SelectedManager = store.Manager != null && store.Manager.HasValue
            ? Managers.FirstOrDefault(m => m.Id == store.Manager.Id)
            : Managers.FirstOrDefault(m => m.Id == string.Empty);
        SetBusy(false, $"Editing: {store.Name}");
    }

    [RelayCommand]
    public void ClearForm()
    {
        EditingId       = string.Empty;
        IsEditing       = false;
        Name            = string.Empty;
        Phone           = string.Empty;
        Email           = string.Empty;
        State           = string.Empty;
        City            = string.Empty;
        Pincode         = string.Empty;
        FullAddress     = string.Empty;
        IsFranchise     = false;
        IsActive        = true;
        SelectedManager = Managers.FirstOrDefault(m => m.Id == string.Empty);
        ClearError();
    }

    [RelayCommand]
    public async Task ToggleActiveAsync(Store? store)
    {
        if (store == null) return;
        if (!CanUpdate) { SetError("You don't have permission to update stores."); return; }

        SetBusy(true, "Updating…");
        try
        {
            var result = await _storeService.SetActiveAsync(store.Id, !store.IsActive);
            if (result.Success)
            {
                SetBusy(false, store.IsActive ? "Store deactivated." : "Store activated.");
                await LoadStoresAsync();
                if (IsEditing && EditingId == store.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Update failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadStoresAsync(); }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        CurrentPage = 1;
        await LoadStoresAsync();
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadStoresAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadStoresAsync();
    }

    private async Task LoadStoresAsync()
    {
        SetBusy(true, "Loading stores…");
        try
        {
            var search = string.IsNullOrWhiteSpace(SearchQuery) ? null : SearchQuery.Trim();
            var paged = await _storeService.GetPagedAsync(CurrentPage, PageSize, search);
            Stores.Clear();
            foreach (var s in paged.Items) Stores.Add(s);
            TotalCount  = paged.TotalCount;
            TotalPages  = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private StoreRequest BuildRequest() => new()
    {
        Name = Name.Trim(),
        Address = new EntityAddress
        {
            State       = State.Trim(),
            City        = City.Trim(),
            Pincode     = Pincode.Trim(),
            FullAddress = FullAddress.Trim(),
        },
        Contact = new WarehouseContactRequest
        {
            Phone = Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
        },
        ManagerId = string.IsNullOrWhiteSpace(SelectedManager?.Id) ? null : SelectedManager!.Id,
        StoreType = IsFranchise ? "franchise" : "company",
    };
}
