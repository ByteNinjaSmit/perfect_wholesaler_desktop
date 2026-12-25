using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>How much a role can do inside one area of the app.</summary>
public enum AreaAccess
{
    /// <summary>Read (and export) only.</summary>
    View = 0,
    /// <summary>Can create and/or edit, but never delete or cancel.</summary>
    Edit = 1,
    /// <summary>Can also delete or cancel.</summary>
    Full = 2,
}

/// <summary>One summary chip: an app area and the strongest access the role has inside it.</summary>
public sealed record PermissionChip(string Area, AreaAccess Access)
{
    public string Text => $"{Area}: {AccessLabel(Access)}";

    public static string AccessLabel(AreaAccess access) => access switch
    {
        AreaAccess.Full => "Full",
        AreaAccess.Edit => "Create/Edit",
        _ => "View",
    };
}

/// <summary>
/// Turns a raw permission matrix into a handful of readable chips (one per app area) so a
/// non-technical owner can see what a preset does without reading 30 module rows.
/// Pure: no UI, no I/O.
/// </summary>
public static class RolePermissionSummary
{
    private const string OtherArea = "Other";

    // Area label -> modules that belong to it. Order here is the chip order.
    private static readonly (string Area, string[] Modules)[] Areas =
    {
        ("Sales & Billing", new[] { AppModules.Sales, AppModules.Returns, AppModules.Parties, AppModules.FranchiseSales, AppModules.WarehouseSales }),
        ("Purchasing",      new[] { AppModules.Purchases }),
        ("Stock",           new[] { AppModules.Products, AppModules.Inventory, AppModules.OpeningStock, AppModules.StockReduction, AppModules.Pricing, AppModules.Transfers,
                                    AppModules.DeadStock, AppModules.StockAudit, AppModules.InventoryLoss, AppModules.BranchRequests }),
        ("Cash & Money",    new[] { AppModules.CashSessions, AppModules.CashBank, AppModules.CashExchanges, AppModules.CashAdvances,
                                    AppModules.Payments, AppModules.Expenses, AppModules.OtherIncome }),
        ("Staff & Payroll", new[] { AppModules.Staff, AppModules.StaffAttendance, AppModules.StaffSalary, AppModules.StaffIncentive }),
        ("Audit & GST",     new[] { AppModules.AuditLogs, AppModules.GstReports }),
        ("Setup",           new[] { AppModules.Users, AppModules.Roles, AppModules.Business, AppModules.Stores, AppModules.Warehouse }),
    };

    /// <summary>Strongest access of one module row, or null when nothing is granted.</summary>
    public static AreaAccess? AccessOf(ModulePermission p)
    {
        if (p.Delete) return AreaAccess.Full;
        if (p.Create || p.Update) return AreaAccess.Edit;
        if (p.Read || p.Export) return AreaAccess.View;
        return null;
    }

    /// <summary>One chip per area in which the role has any access, in a fixed area order.</summary>
    public static IReadOnlyList<PermissionChip> Build(IEnumerable<ModulePermission> permissions)
    {
        var byArea = new Dictionary<string, AreaAccess>();
        foreach (var p in permissions)
        {
            var access = AccessOf(p);
            if (access is null) continue;

            var area = AreaOf(p.Module);
            byArea[area] = byArea.TryGetValue(area, out var current) && current >= access.Value ? current : access.Value;
        }

        var order = Areas.Select(a => a.Area).Append(OtherArea).ToList();
        return order
            .Where(byArea.ContainsKey)
            .Select(area => new PermissionChip(area, byArea[area]))
            .ToList();
    }

    private static string AreaOf(string module)
    {
        foreach (var (area, modules) in Areas)
            if (modules.Contains(module, StringComparer.OrdinalIgnoreCase)) return area;
        return OtherArea;
    }
}

/// <summary>User-facing text for the outcome of applying preset roles. Pure, so it is unit tested.</summary>
public static class RolePresetResultMapper
{
    public static string Describe(ApplyRolePresetsResult? result)
    {
        if (result is null) return "No response from server.";

        var created = result.Created.Count;
        var skipped = result.Skipped.Count;
        if (created == 0 && skipped == 0) return "Nothing to add.";
        if (created == 0) return $"Nothing new to add — {skipped} preset(s) already exist.";

        var names = string.Join(", ", result.Created.Select(r => r.Name));
        var text = $"Added {created} role(s): {names}.";
        return skipped > 0 ? $"{text} {skipped} already existed and were skipped." : text;
    }
}
