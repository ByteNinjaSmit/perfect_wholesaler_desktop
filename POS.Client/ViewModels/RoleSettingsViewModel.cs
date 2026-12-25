using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

public partial class RoleSettingsViewModel : BaseViewModel
{
    private readonly IRoleService _roleService;
    private readonly IPermissionService _permissions;
    private readonly IRolePresetDialogService _presetDialog;

    // ── Form ──────────────────────────────────────────────────────────
    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty] private bool   _isEditing;
    [ObservableProperty] private bool   _isSystemRole;
    [ObservableProperty] private string _roleName = string.Empty;
    [ObservableProperty] private string _roleDescription = string.Empty;

    // Predefined role templates — selecting one pre-fills the matrix.
    [ObservableProperty] private RolePreset? _selectedPreset;
    private bool _suppressPreset;

    public IReadOnlyList<RolePreset> Presets => RolePresets.All;

    public ObservableCollection<PermissionRow> PermissionRows { get; } = new();
    public ObservableCollection<Role> Roles { get; } = new();

    /// <summary>Raised so the view can show the read-only details window.</summary>
    public event Action<RecordDetails>? DetailsRequested;

    public bool CanCreate => _permissions.CanCreate(AppModules.Roles);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.Roles);
    public bool CanDelete => _permissions.CanDelete(AppModules.Roles);

    /// <summary>The "Add preset roles" button needs the same permission the server checks for creating a role.</summary>
    public bool CanAddPresets => CanCreate;

    // System roles are immutable on the server — block edit/save for them.
    public bool CanSaveCurrent => IsEditing ? (CanUpdate && !IsSystemRole) : CanCreate;

    public RoleSettingsViewModel(IRoleService roleService, IPermissionService permissions,
        IRolePresetDialogService presetDialog)
    {
        _roleService = roleService;
        _permissions = permissions;
        _presetDialog = presetDialog;
        BuildEmptyMatrix();
        _selectedPreset = RolePresets.Custom;
    }

    // Applies the chosen template to the matrix (and name, when creating fresh).
    partial void OnSelectedPresetChanged(RolePreset? value)
    {
        if (_suppressPreset || value is null || IsSystemRole) return;

        BuildEmptyMatrix();
        foreach (var p in value.Permissions)
        {
            var row = PermissionRows.FirstOrDefault(r =>
                string.Equals(r.ModuleKey, p.Module, StringComparison.OrdinalIgnoreCase));
            if (row == null) continue;
            row.Create = p.Create;
            row.Read   = p.Read;
            row.Update = p.Update;
            row.Delete = p.Delete;
            row.Export = p.Export;
        }

        // For a brand-new role with no name yet, seed the name from the template.
        if (!IsEditing && !value.IsCustom && string.IsNullOrWhiteSpace(RoleName))
            RoleName = value.Name;
    }

    [RelayCommand]
    public async Task InitAsync() => await LoadRolesAsync();

    private void BuildEmptyMatrix()
    {
        PermissionRows.Clear();
        foreach (var m in ModuleCatalog.All)
            PermissionRows.Add(new PermissionRow(m.Key, m.Label));
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (!CanSaveCurrent)
        {
            SetError(IsSystemRole
                ? "System roles cannot be modified."
                : "You don't have permission to save roles.");
            return;
        }
        if (string.IsNullOrWhiteSpace(RoleName) || RoleName.Trim().Length < 2)
        {
            SetError("Role name is required (min 2 characters).");
            return;
        }

        var permissions = PermissionRows
            .Where(r => r.HasAny)
            .Select(r => new ModulePermission
            {
                Module = r.ModuleKey,
                Create = r.Create,
                Read   = r.Read,
                Update = r.Update,
                Delete = r.Delete,
                Export = r.Export,
            })
            .ToList();

        if (permissions.Count == 0)
        {
            SetError("Grant at least one module permission.");
            return;
        }

        // Create: omit a blank description (null); update: send "" so a cleared box really clears it.
        var description = RoleDescription.Trim();
        var request = new RoleRequest
        {
            Name = RoleName.Trim(),
            Description = description.Length > 0 || IsEditing ? description : null,
            Permissions = permissions,
        };

        SetBusy(true, IsEditing ? "Updating role…" : "Creating role…");
        try
        {
            var result = IsEditing && !string.IsNullOrEmpty(EditingId)
                ? await _roleService.UpdateAsync(EditingId, request)
                : await _roleService.CreateAsync(request);

            if (result.Success)
            {
                SetBusy(false, IsEditing ? "Role updated." : "Role created.");
                ClearForm();
                await LoadRolesAsync();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Save failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    /// <summary>Read-only details of a role (double-click / Enter on its row). Never touches the editor.</summary>
    [RelayCommand]
    public void ViewRole(Role? role)
    {
        if (role == null) return;
        DetailsRequested?.Invoke(RecordDetailsBuilder.ForRole(role));
    }

    [RelayCommand]
    public void EditRole(Role? role)
    {
        if (role == null) return;
        EditingId    = role.Id;
        IsEditing    = true;
        IsSystemRole = role.IsSystem;
        RoleName     = role.Name;
        RoleDescription = role.Description ?? string.Empty;

        // Editing an existing role → detach any template selection without reapplying.
        _suppressPreset = true;
        SelectedPreset = RolePresets.Custom;
        _suppressPreset = false;

        BuildEmptyMatrix();
        foreach (var perm in role.Permissions)
        {
            var row = PermissionRows.FirstOrDefault(r =>
                string.Equals(r.ModuleKey, perm.Module, StringComparison.OrdinalIgnoreCase));
            if (row == null) continue;
            row.Create = perm.Create;
            row.Read   = perm.Read;
            row.Update = perm.Update;
            row.Delete = perm.Delete;
            row.Export = perm.Export;
        }

        OnPropertyChanged(nameof(CanSaveCurrent));
        SetBusy(false, role.IsSystem ? $"Viewing system role: {role.Name}" : $"Editing: {role.Name}");
    }

    [RelayCommand]
    public void ClearForm()
    {
        EditingId    = string.Empty;
        IsEditing    = false;
        IsSystemRole = false;
        RoleName     = string.Empty;
        RoleDescription = string.Empty;
        BuildEmptyMatrix();
        _suppressPreset = true;
        SelectedPreset = RolePresets.Custom;
        _suppressPreset = false;
        OnPropertyChanged(nameof(CanSaveCurrent));
        ClearError();
    }

    /// <summary>Opens the preset picker; on success reloads the roles list and reports what was added.</summary>
    [RelayCommand]
    public async Task AddPresetRolesAsync()
    {
        if (!CanAddPresets) { SetError("You don't have permission to create roles."); return; }

        var message = await _presetDialog.ShowAsync();
        if (message is null) return;

        await LoadRolesAsync();
        ClearError();
        SetBusy(false, message);
    }

    [RelayCommand]
    public async Task DeleteRoleAsync(Role? role)
    {
        if (role == null) return;
        if (role.IsSystem) { SetError("System roles cannot be deleted."); return; }
        if (!CanDelete) { SetError("You don't have permission to delete roles."); return; }

        if (!DialogService.Confirm($"Delete role '{role.Name}'? This cannot be undone.", "Confirm Delete"))
            return;

        SetBusy(true, "Deleting…");
        try
        {
            var result = await _roleService.DeleteAsync(role.Id);
            if (result.Success)
            {
                SetBusy(false, "Role deleted.");
                await LoadRolesAsync();
                if (IsEditing && EditingId == role.Id) ClearForm();
            }
            else { SetError(result.Message.Length > 0 ? result.Message : "Delete failed."); }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    private async Task LoadRolesAsync()
    {
        SetBusy(true, "Loading roles…");
        try
        {
            var roles = await _roleService.GetAllAsync();
            Roles.Clear();
            foreach (var r in roles) Roles.Add(r);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(CanSaveCurrent));
    partial void OnIsSystemRoleChanged(bool value) => OnPropertyChanged(nameof(CanSaveCurrent));
}
