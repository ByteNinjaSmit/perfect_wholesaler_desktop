namespace POS.Client.Constants;

/// <summary>One module's CRUD (+ export) grant inside a preset.</summary>
public sealed record PresetPermission(string Module, bool Create, bool Read, bool Update, bool Delete, bool Export = false);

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
    private static PresetPermission RU(string m)   => new(m, false, true, true, false);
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
            RW(AppModules.InventoryLoss),
            RW(AppModules.StockAudit),
            RW(AppModules.BranchRequests),   // warehouse side: approve / reject / fulfil
        }),

        new("Accountant", new List<PresetPermission>
        {
            Full(AppModules.CashBank),
            RW(AppModules.Payments),
            RW(AppModules.Expenses),
            RW(AppModules.OtherIncome),
            RO(AppModules.InventoryLoss),
            RO(AppModules.StockAudit),
            RO(AppModules.Sales),
            RO(AppModules.Purchases),
            RO(AppModules.Parties),
            RO(AppModules.Returns),
        }),

        // Store Manager — scoped to their own store. Warehouse-domain operations
        // (Purchase Invoice, Purchase Return, Franchise Sale, Transfer Stock) are
        // NOT granted; the manager only reads franchise/transfer REPORTS for their
        // store. No PURCHASES module at all → purchase invoice, purchase return and
        // purchase reports are hidden. Products are view-only (no new items).
        new("Store Manager", new List<PresetPermission>
        {
            Full(AppModules.Sales),           // sell + cancel own-store sales (customer typed inline on the bill)
            RW(AppModules.Returns),           // create/edit SALE returns (purchase returns live under PURCHASES)
            RO(AppModules.Products),          // view items only — cannot create/edit
            RU(AppModules.Inventory),         // view + adjust own-store stock (no create/delete)
            RO(AppModules.Transfers),         // Transfer REPORT only — cannot create transfers
            RO(AppModules.FranchiseSales),    // Franchise REPORT only — cannot raise franchise sales
            RW(AppModules.Payments),
            RW(AppModules.Expenses),
            RO(AppModules.CashBank),
            RO(AppModules.Stores),
            RO(AppModules.Users),
            // Day-to-day store operations: a store cannot bill without an open cash session.
            RW(AppModules.CashSessions),
            RW(AppModules.CashAdvances),
            RW(AppModules.CashExchanges),
            RW(AppModules.StaffAttendance),
            RW(AppModules.DeadStock),
            RW(AppModules.OtherIncome),
            RW(AppModules.InventoryLoss),
            RW(AppModules.StockAudit),
            RW(AppModules.BranchRequests),   // raise + cancel own requests
            // NO Parties module → Suppliers/Customers screen hidden (no purchasing = no
            // supplier management; sale customers are entered inline, not from Parties).
        }),

        // Warehouse Operator — head-office user (NO store assigned) who bills from the warehouse at
        // the wholesale rate. No Sales / Returns / CashSessions: warehouse bills are not store bills,
        // and warehouse money lands in company accounts (read-only Cash & Bank for the account pickers).
        new("Warehouse Operator", new List<PresetPermission>
        {
            RW(AppModules.WarehouseSales),
            RW(AppModules.Purchases),
            RW(AppModules.Transfers),
            RW(AppModules.FranchiseSales),
            RW(AppModules.Parties),
            RW(AppModules.BranchRequests),
            Full(AppModules.Inventory),
            RO(AppModules.Products),
            RO(AppModules.Pricing),
            RO(AppModules.CashBank),
            RO(AppModules.Warehouse),
            RO(AppModules.Stores),
            RO(AppModules.Business),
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
            RO(AppModules.InventoryLoss),
            RO(AppModules.StockAudit),
            RO(AppModules.BranchRequests),
        }),
    };
}
