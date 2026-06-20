namespace POS.Client.Constants;

/// <summary>One module's CRUD grant inside a preset.</summary>
public sealed record PresetPermission(string Module, bool Create, bool Read, bool Update, bool Delete);

/// <summary>A predefined role template — a name plus a ready-made permission set.</summary>
public sealed record RolePreset(string Name, IReadOnlyList<PresetPermission> Permissions)
{
    public bool IsCustom => Permissions.Count == 0;
}

/// <summary>
/// Static, ready-to-apply role templates for the Role editor. Selecting one
/// pre-fills the permission matrix; the user can still tweak before saving.
/// Keys come from <see cref="AppModules"/> so they match the server Module enum.
/// </summary>
public static class RolePresets
{
    // Grant helpers keep the preset definitions terse and readable.
    private static PresetPermission Full(string m) => new(m, true, true, true, true);
    private static PresetPermission RW(string m)   => new(m, true, true, true, false);
    private static PresetPermission RO(string m)   => new(m, false, true, false, false);

    public static readonly RolePreset Custom = new("— Custom —", new List<PresetPermission>());

    public static readonly IReadOnlyList<RolePreset> All = new List<RolePreset>
    {
        Custom,

        new("Cashier", new List<PresetPermission>
        {
            RW(AppModules.Sales),
            RW(AppModules.Returns),
            RO(AppModules.Parties),
            RO(AppModules.Products),
            RO(AppModules.Inventory),
            RW(AppModules.Payments),
            RO(AppModules.CashBank),
            RW(AppModules.CashSessions),
        }),

        new("Sales Executive", new List<PresetPermission>
        {
            RW(AppModules.Sales),
            RW(AppModules.Parties),
            RO(AppModules.Products),
            RO(AppModules.Inventory),
            RW(AppModules.Returns),
        }),

        new("Inventory Staff", new List<PresetPermission>
        {
            RW(AppModules.Products),
            RW(AppModules.Inventory),
            RW(AppModules.Transfers),
            RO(AppModules.Purchases),
            RO(AppModules.DeadStock),
        }),

        new("Accountant", new List<PresetPermission>
        {
            Full(AppModules.CashBank),
            RW(AppModules.Payments),
            RW(AppModules.Expenses),
            RW(AppModules.OtherIncome),
            RO(AppModules.Sales),
            RO(AppModules.Purchases),
            RO(AppModules.Parties),
            RO(AppModules.Returns),
        }),

        new("Store Manager", new List<PresetPermission>
        {
            Full(AppModules.Sales),
            Full(AppModules.Purchases),
            Full(AppModules.Parties),
            Full(AppModules.Products),
            Full(AppModules.Inventory),
            Full(AppModules.Transfers),
            Full(AppModules.Returns),
            RW(AppModules.Payments),
            RW(AppModules.Expenses),
            RO(AppModules.CashBank),
            RO(AppModules.Stores),
            RO(AppModules.Users),
        }),

        new("Read-Only / Auditor", new List<PresetPermission>
        {
            RO(AppModules.Sales),
            RO(AppModules.Purchases),
            RO(AppModules.Parties),
            RO(AppModules.Products),
            RO(AppModules.Inventory),
            RO(AppModules.Transfers),
            RO(AppModules.Returns),
            RO(AppModules.Payments),
            RO(AppModules.Expenses),
            RO(AppModules.CashBank),
            RO(AppModules.OtherIncome),
            RO(AppModules.DeadStock),
        }),
    };
}
