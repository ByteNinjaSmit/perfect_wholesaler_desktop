using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Settings;

namespace POS.Client.ViewModels;

public partial class UserSettingsViewModel : BaseViewModel
{
    private readonly IUserService _userService;
    private readonly IRoleService _roleService;
    private readonly IStoreService _storeService;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _auth;
    private readonly IRolePresetDialogService _presetDialog;

    private const int PageSize = 30;

    // ── Form ──────────────────────────────────────────────────────────
    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty] private bool   _isEditing;
    [ObservableProperty] private string _name      = string.Empty;
    [ObservableProperty] private string _username  = string.Empty;
    [ObservableProperty] private string _email     = string.Empty;
    [ObservableProperty] private string _mobile    = string.Empty;
    [ObservableProperty] private string _password  = string.Empty;
    [ObservableProperty] private Role?  _selectedRole;
    // True while the server catalogue still has presets this business has not added yet.
    [ObservableProperty] private bool   _presetsMissing;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private bool   _isActive  = true;

    // ── List / search / pagination ────────────────────────────────────
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private int    _currentPage = 1;
    [ObservableProperty] private int    _totalPages  = 1;
    [ObservableProperty] private int    _totalCount;
    [ObservableProperty] private bool   _hasNextPage;
    [ObservableProperty] private bool   _hasPrevPage;

    public ObservableCollection<AppUser> Users { get; } = new();
    public ObservableCollection<Role> Roles { get; } = new();
    public ObservableCollection<Store> Stores { get; } = new();

    /// <summary>Raised so the view can show the read-only details window.</summary>
    public event Action<RecordDetails>? DetailsRequested;

    public bool CanCreate => _permissions.CanCreate(AppModules.Users);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Users);
    public bool CanDelete => _permissions.CanDelete(AppModules.Users);

    /// <summary>
    /// Resetting another user's password is a super-admin-only action — the
    /// server enforces the same rule, this only hides the button.
    /// </summary>
    /// <summary>Hint under the Store Scope picker (warehouse roles need a central user).</summary>
    public string StoreScopeHint => UserScopeLabels.CentralScopeHint;

    public bool CanResetPassword => _permissions.IsSuperAdmin;

    /// <summary>Selected role's description, shown as small text under the role combo.</summary>
    public string SelectedRoleDescription => SelectedRole?.Description?.Trim() ?? string.Empty;
    public bool HasSelectedRoleDescription => SelectedRoleDescription.Length > 0;

    /// <summary>Offer the preset dialog inline only to someone who may create roles and only while some preset is missing.</summary>
    public bool CanAddPresetRoles => _permissions.CanCreate(AppModules.Roles);
    public bool ShowAddPresetsLink => CanAddPresetRoles && PresetsMissing;

    partial void OnSelectedRoleChanged(Role? value)
    {
        OnPropertyChanged(nameof(SelectedRoleDescription));
        OnPropertyChanged(nameof(HasSelectedRoleDescription));
    }

    partial void OnPresetsMissingChanged(bool value) => OnPropertyChanged(nameof(ShowAddPresetsLink));

    // Password only required when creating a new user.
    public bool ShowPassword => !IsEditing;

    public UserSettingsViewModel(IUserService userService, IRoleService roleService,
        IStoreService storeService, IPermissionService permissions, IAuthService auth,
        IRolePresetDialogService presetDialog)
    {
        _userService = userService;
        _roleService = roleService;
        _storeService = storeService;
        _permissions = permissions;
        _auth = auth;
        _presetDialog = presetDialog;
    }

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(ShowPassword));

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadLookupsAsync();
        await LoadUsersAsync();
    }

    private async Task LoadLookupsAsync()
    {
        await ReloadRolesAsync();

        try
        {
            var stores = await _storeService.GetAllAsync();
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = UserScopeLabels.CentralOption });
            foreach (var s in stores) Stores.Add(s);
        }
        catch { /* store list optional */ }
    }

    /// <summary>
    /// Refreshes the role combo (and whether presets are still missing) without touching any
    /// other form field; the previously selected role stays selected when it still exists.
    /// </summary>
    private async Task ReloadRolesAsync()
    {
        var keepRoleId = SelectedRole?.Id;
        try
        {
            var roles = await _roleService.GetAllAsync();
            Roles.Clear();
            foreach (var r in roles) Roles.Add(r);
            if (!string.IsNullOrEmpty(keepRoleId))
                SelectedRole = Roles.FirstOrDefault(r => r.Id == keepRoleId);
        }
        catch { /* role list optional for display */ }

        PresetsMissing = false;
        if (CanAddPresetRoles)
        {
            try { PresetsMissing = (await _roleService.GetPresetsAsync()).Any(p => !p.Created); }
            catch { /* link is a convenience; hide it when the catalogue is unavailable */ }
        }
    }

    /// <summary>Opens the shared preset dialog, then reloads the role combo and keeps the form as-is.</summary>
    [RelayCommand]
    public async Task AddPresetRolesAsync()
    {
        if (!CanAddPresetRoles) { SetError("You don't have permission to create roles."); return; }

        var message = await _presetDialog.ShowAsync();
        if (message is null) return;

        await ReloadRolesAsync();
        ClearError();
        SetBusy(false, message);
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (IsEditing ? !CanUpdate : !CanCreate)
        {
            SetError("You don't have permission to save users.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length < 2)
        {
            SetError("Name is required (min 2 characters).");
            return;
        }
        var usernameError = UsernamePolicy.Validate(Username);
        if (usernameError != null) { SetError(usernameError); return; }
        if (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@'))
        {
            SetError("Enter a valid email or leave it blank.");
            return;
        }
        if (!IndianFormats.IsValidMobile(Mobile))
        {
            SetError(IndianFormats.MobileMessage);
            return;
        }
        if (SelectedRole == null || string.IsNullOrEmpty(SelectedRole.Id))
        {
            SetError("Please select a role.");
            return;
        }
        if (!IsEditing)
        {
            var passwordError = PasswordPolicy.Validate(Password);
            if (passwordError != null) { SetError(passwordError); return; }
        }

        SetBusy(true, IsEditing ? "Updating user…" : "Creating user…");
        try
        {
            var storeId = string.IsNullOrWhiteSpace(SelectedStore?.Id) ? null : SelectedStore!.Id;
            var username = UsernamePolicy.Normalize(Username);
            var email = Email.Trim();
            var mobile = IndianFormats.NormalizeMobile(Mobile);
            ApiResponse<AppUser> result;

            if (IsEditing && !string.IsNullOrEmpty(EditingId))
            {
                result = await _userService.UpdateAsync(EditingId, new UserUpdateRequest
                {
                    Name     = Name.Trim(),
                    Username = username,
                    Email    = email,   // "" clears the stored email
                    Mobile   = mobile,  // "" clears the stored mobile
                    RoleId   = SelectedRole.Id,
                    StoreId  = storeId,
                    IsActive = IsActive,
                });
            }
            else
            {
                result = await _userService.CreateAsync(new UserCreateRequest
                {
                    Name     = Name.Trim(),
                    Username = username,
                    Email    = email.Length > 0 ? email : null,
                    Mobile   = mobile.Length > 0 ? mobile : null,
                    Password = Password,
                    RoleId   = SelectedRole.Id,
                    StoreId  = storeId,
                });
            }

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "User updated." : "User created.");
                ClearForm();
                await LoadUsersAsync();
            }
            else
            {
                SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    /// <summary>Read-only details of a user (double-click / Enter on its row). Never touches the form.</summary>
    [RelayCommand]
    public void ViewUser(AppUser? user)
    {
        if (user == null) return;
        var roleDescription = Roles.FirstOrDefault(r => r.Id == user.Role?.Id)?.Description;
        DetailsRequested?.Invoke(RecordDetailsBuilder.ForUser(user, roleDescription));
    }

    [RelayCommand]
    public void EditUser(AppUser? user)
    {
        if (user == null) return;
        EditingId    = user.Id;
        IsEditing    = true;
        Name         = user.Name;
        Username     = user.Username ?? string.Empty;
        Email        = user.Email ?? string.Empty;
        Mobile       = user.Mobile ?? string.Empty;
        Password     = string.Empty;
        IsActive     = user.IsActive;
        SelectedRole = Roles.FirstOrDefault(r => r.Id == user.Role?.Id);
        SelectedStore = user.Store != null && user.Store.HasValue
            ? Stores.FirstOrDefault(s => s.Id == user.Store.Id)
            : Stores.FirstOrDefault(s => s.Id == string.Empty);
        SetBusy(false, $"Editing: {user.Name}");
    }

    [RelayCommand]
    public void ClearForm()
    {
        EditingId     = string.Empty;
        IsEditing     = false;
        Name          = string.Empty;
        Username      = string.Empty;
        Email         = string.Empty;
        Mobile        = string.Empty;
        Password      = string.Empty;
        IsActive      = true;
        SelectedRole  = null;
        SelectedStore = Stores.FirstOrDefault(s => s.Id == string.Empty);
        ClearError();
    }

    [RelayCommand]
    public async Task ToggleActiveAsync(AppUser? user)
    {
        if (user == null) return;

        if (user.IsActive)
        {
            if (!CanDelete) { SetError("You don't have permission to deactivate users."); return; }
            SetBusy(true, "Deactivating…");
            try
            {
                var result = await _userService.DeactivateAsync(user.Id);
                if (result.Success) { SetBusy(false, "User deactivated."); await LoadUsersAsync(); }
                else SetError(result.Message.Length > 0 ? result.Message : "Deactivate failed.");
            }
            catch (Exception ex) { SetError(ex.Message); }
            finally { SetBusy(false, StatusMessage); }
        }
        else
        {
            if (!CanUpdate) { SetError("You don't have permission to update users."); return; }
            SetBusy(true, "Activating…");
            try
            {
                var result = await _userService.UpdateAsync(user.Id, new UserUpdateRequest
                {
                    Name     = user.Name,
                    RoleId   = user.Role?.Id ?? string.Empty,
                    StoreId  = user.Store != null && user.Store.HasValue ? user.Store.Id : null,
                    IsActive = true,
                });
                if (result.Success) { SetBusy(false, "User activated."); await LoadUsersAsync(); }
                else SetError(result.Message.Length > 0 ? result.Message : "Activate failed.");
            }
            catch (Exception ex) { SetError(ex.Message); }
            finally { SetBusy(false, StatusMessage); }
        }
    }

    /// <summary>
    /// Open the super-admin password reset dialog for one user. The dialog owns
    /// the API call; this only gates access and reports the outcome.
    /// </summary>
    [RelayCommand]
    public void ResetPassword(AppUser? user)
    {
        if (user == null) return;

        if (!CanResetPassword)
        {
            SetError("Only a super admin can reset another user's password.");
            return;
        }

        // Self-reset is refused by the server too — pre-empt it with a clearer message.
        if (string.Equals(user.Username, _auth.CurrentUser?.Username, StringComparison.OrdinalIgnoreCase))
        {
            SetError("Use Change Password to update your own account.");
            return;
        }

        var dialog = new ResetPasswordWindow(_userService, user)
        {
            Owner = Application.Current?.MainWindow,
        };

        if (dialog.ShowDialog() == true)
        {
            ClearError();
            SetBusy(false, dialog.ResultMessage);
        }
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadUsersAsync(); }

    [RelayCommand]
    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        CurrentPage = 1;
        await LoadUsersAsync();
    }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadUsersAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadUsersAsync();
    }

    private async Task LoadUsersAsync()
    {
        SetBusy(true, "Loading users…");
        try
        {
            var search = string.IsNullOrWhiteSpace(SearchQuery) ? null : SearchQuery.Trim();
            var paged = await _userService.GetPagedAsync(CurrentPage, PageSize, search);
            Users.Clear();
            foreach (var u in paged.Items) Users.Add(u);
            TotalCount  = paged.TotalCount;
            TotalPages  = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
