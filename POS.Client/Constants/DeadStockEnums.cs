using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Constants;

/// <summary>
/// Dead Stock Inventory enums + display labels. Values MUST match the server
/// (shared/constants/dead-stock-inventory.ts). UI binds to the <c>*Options</c>
/// lists so no enum strings are hardcoded in views/viewmodels.
/// </summary>
public static class DeadStockEnums
{
    public sealed class Option
    {
        public string? Value { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private static Option Opt(string? value, string label) => new() { Value = value, Label = label };

    // ── Location type ───────────────────────────────────────────────
    public const string LocationWarehouse = "warehouse";
    public const string LocationStore = "store";

    // ── Reason ──────────────────────────────────────────────────────
    /// <summary>Reasons meaning the goods can no longer be sold - deducted from sellable stock by default.</summary>
    public static readonly IReadOnlySet<string> UnsellableReasons = new HashSet<string>
    {
        "damaged", "expired", "supplier_defect", "breakage", "quality_issue",
    };

    public static readonly IReadOnlyList<Option> ReasonOptions = new[]
    {
        Opt("damaged", "Damaged"),
        Opt("expired", "Expired"),
        Opt("customer_return", "Customer Return"),
        Opt("supplier_defect", "Supplier Defect"),
        Opt("breakage", "Breakage"),
        Opt("obsolete", "Obsolete"),
        Opt("quality_issue", "Quality Issue"),
        Opt("other", "Other"),
    };

    // ── Condition ───────────────────────────────────────────────────
    public static readonly IReadOnlyList<Option> ConditionOptions = new[]
    {
        Opt("damaged", "Damaged"),
        Opt("expired", "Expired"),
        Opt("defective", "Defective"),
        Opt("repairable", "Repairable"),
        Opt("scrap", "Scrap"),
        Opt("usable", "Usable"),
    };

    // ── Status ──────────────────────────────────────────────────────
    public const string StatusInStock = "in_stock";
    public const string StatusWrittenOff = "written_off";
    public const string StatusReturnedToVendor = "returned_to_vendor";
    public const string StatusCleared = "cleared";
    public const string StatusDisposed = "disposed";

    public static readonly IReadOnlyList<Option> StatusOptions = new[]
    {
        Opt("in_stock", "In Stock"),
        Opt("written_off", "Written Off"),
        Opt("returned_to_vendor", "Returned to Vendor"),
        Opt("cleared", "Cleared"),
        Opt("disposed", "Disposed"),
    };

    // ── Source type ─────────────────────────────────────────────────
    public static readonly IReadOnlyList<Option> SourceTypeOptions = new[]
    {
        Opt("manual", "Manual"),
        Opt("sale_return", "Sale Return"),
        Opt("purchase_return", "Purchase Return"),
        Opt("inventory_loss", "Inventory Loss"),
        Opt("transfer", "Transfer"),
    };

    // Filter dropdowns include an "All" sentinel (null value = no filter).
    public static readonly IReadOnlyList<Option> StatusFilterOptions =
        new[] { Opt(null, "All Status") }.Concat(StatusOptions).ToList();

    public static readonly IReadOnlyList<Option> ReasonFilterOptions =
        new[] { Opt(null, "All Reasons") }.Concat(ReasonOptions).ToList();

    // ── Label resolvers (grid display) ──────────────────────────────
    public static string ReasonLabel(string value) => Label(ReasonOptions, value);
    public static string ConditionLabel(string value) => Label(ConditionOptions, value);
    public static string StatusLabel(string value) => Label(StatusOptions, value);
    public static string SourceTypeLabel(string value) => Label(SourceTypeOptions, value);

    // Status badge colour (hex) for the grid.
    public static string StatusColor(string value) => value switch
    {
        StatusInStock => "#1B7A33",
        StatusWrittenOff => "#C62828",
        StatusReturnedToVendor => "#1565C0",
        StatusCleared => "#6A1B9A",
        StatusDisposed => "#455A64",
        _ => "#555555",
    };

    private static string Label(IReadOnlyList<Option> opts, string value) =>
        opts.FirstOrDefault(o => o.Value == value)?.Label ?? value;
}
