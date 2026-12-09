using POS.Client.Constants;
using POS.Client.Services.Help;
using POS.Client.Services.Interfaces;

namespace POS.Client.Tests.Help;

/// <summary>Permission stub: grants exactly the listed modules (or everything for a super admin).</summary>
internal sealed class FakePermissions : IPermissionService
{
    private readonly HashSet<string> _modules;

    public FakePermissions(bool isSuperAdmin = false, params string[] modules)
    {
        IsSuperAdmin = isSuperAdmin;
        _modules = new HashSet<string>(modules);
    }

    public bool IsSuperAdmin { get; }
    public bool IsCentralUser => IsSuperAdmin;
    public bool CanUseWarehouseModule(string module, PermissionAction action) => IsCentralUser && Can(module, action);
    public bool Can(string module, PermissionAction action) => IsSuperAdmin || _modules.Contains(module);
    public bool CanCreate(string module) => Can(module, PermissionAction.Create);
    public bool CanRead(string module) => Can(module, PermissionAction.Read);
    public bool CanUpdate(string module) => Can(module, PermissionAction.Update);
    public bool CanDelete(string module) => Can(module, PermissionAction.Delete);
    public bool CanExport(string module) => Can(module, PermissionAction.Export);
    public bool HasModule(string module) => IsSuperAdmin || _modules.Contains(module);
}

internal static class HelpTestSupport
{
    /// <summary>The real embedded Help JSON, loaded the way the app loads it.</summary>
    public static HelpContentService LoadEmbedded() => new();
}
