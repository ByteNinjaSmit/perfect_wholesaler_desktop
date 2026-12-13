using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Reads the current user's permission matrix (populated at login from
/// /auth/me/permissions) and answers module/action access questions.
/// </summary>
public class PermissionService : IPermissionService
{
    private readonly IAuthService _auth;

    public PermissionService(IAuthService auth) => _auth = auth;

    public bool IsSuperAdmin =>
        string.Equals(_auth.CurrentUser?.Role, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase);

    public bool IsCentralUser =>
        IsSuperAdmin || string.IsNullOrWhiteSpace(_auth.CurrentUser?.StoreId);

    public bool CanUseWarehouseModule(string module, PermissionAction action) =>
        IsCentralUser && Can(module, action);

    public bool Can(string module, PermissionAction action)
    {
        // Super admin always passes — backend grants full CRUD anyway.
        if (IsSuperAdmin) return true;

        if (!IsCentralUser && CentralOnlyModules.Keys.Contains(module)) return false;

        ModulePermission? perm = _auth.CurrentUser?.Permissions
            .FirstOrDefault(p => string.Equals(p.Module, module, StringComparison.OrdinalIgnoreCase));

        if (perm is null) return false;

        return action switch
        {
            PermissionAction.Create => perm.Create,
            PermissionAction.Read   => perm.Read,
            PermissionAction.Update => perm.Update,
            PermissionAction.Delete => perm.Delete,
            PermissionAction.Export => perm.Export,
            _ => false,
        };
    }

    public bool CanCreate(string module) => Can(module, PermissionAction.Create);
    public bool CanRead(string module)   => Can(module, PermissionAction.Read);
    public bool CanUpdate(string module) => Can(module, PermissionAction.Update);
    public bool CanDelete(string module) => Can(module, PermissionAction.Delete);
    public bool CanExport(string module) => Can(module, PermissionAction.Export);

    public bool HasModule(string module) => CanRead(module);
}
