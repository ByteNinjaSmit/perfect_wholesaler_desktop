using POS.Client.Constants;

namespace POS.Client.Constants;

/// <summary>Reason codes and goods dispositions of a sale refund without a bill (mirror the server enums).</summary>
public static class SaleRefundEnums
{
    public const string ReasonOther = "other";
    public const string DispositionRestock = "restock";

    private static BusinessOpsEnums.Option Opt(string value, string label) => new() { Value = value, Label = label };

    public static readonly IReadOnlyList<BusinessOpsEnums.Option> ReasonOptions = new[]
    {
        Opt("damaged", "Damaged"),
        Opt("size_issue", "Size issue"),
        Opt("manufacturing_defect", "Manufacturing defect"),
        Opt("wrong_product", "Wrong product"),
        Opt(ReasonOther, "Other"),
    };

    public static readonly IReadOnlyList<BusinessOpsEnums.Option> DispositionOptions = new[]
    {
        Opt(DispositionRestock, "Restock (back on shelf)"),
        Opt("damage_stock", "Damaged (dead stock)"),
        Opt("dead_stock", "Dead stock (unsellable)"),
        Opt("supplier_return", "Hold for supplier return"),
    };

    /// <summary>What happens to the goods by default for a reason; the operator may change it per line.</summary>
    public static string DefaultDisposition(string? reasonCode) => reasonCode switch
    {
        "damaged" => "damage_stock",
        "manufacturing_defect" => "supplier_return",
        _ => DispositionRestock,
    };

    public static string ReasonLabel(string? value) => LabelOf(ReasonOptions, value);
    public static string DispositionLabel(string? value) => LabelOf(DispositionOptions, value);

    private static string LabelOf(IReadOnlyList<BusinessOpsEnums.Option> options, string? value) =>
        options.FirstOrDefault(o => o.Value == value)?.Label ?? (value ?? "—");
}
