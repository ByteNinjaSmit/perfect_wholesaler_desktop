using POS.Client.Constants;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Central RBAC gate for the desktop UI. Resolves module/action access from
/// the current user's permission matrix. Super admins bypass all checks.
/// All UI visibility and navigation guards MUST go through this service so
/// permission logic stays in one place.
/// </summary>
public interface IPermissionService
{
    /// <summary>True when the signed-in user is a super admin (full access).</summary>
    bool IsSuperAdmin { get; }

    /// <summary>
    /// True for a head-office ("central") user: a super admin, or any user with no store assigned.
    /// Warehouse-only screens are reachable by central users only — the server rejects store users too.
    /// </summary>
    bool IsCentralUser { get; }

    /// <summary>
    /// Suppliers and their data (parties, purchases, purchase returns, supplier ledgers and reports)
    /// are head-office only. The server rejects store users on the same endpoints.
    /// </summary>
    bool CanSeeSuppliers => IsCentralUser;

    /// <summary>
    /// <see cref="Can"/> restricted to central users. Single gate for warehouse-only modules
    /// (Warehouse Selling): a store-scoped user is denied even when the role grants the module.
    /// </summary>
    bool CanUseWarehouseModule(string module, PermissionAction action);

    /// <summary>True if the user may perform <paramref name="action"/> on <paramref name="module"/>.</summary>
    bool Can(string module, PermissionAction action);

    bool CanCreate(string module);
    bool CanRead(string module);
    bool CanUpdate(string module);
    bool CanDelete(string module);
    bool CanExport(string module);

    /// <summary>True if the user has any (read) access to the module — used to show/hide entry points.</summary>
    bool HasModule(string module);
}
