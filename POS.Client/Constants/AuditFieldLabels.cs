using POS.Client.Helpers;

namespace POS.Client.Constants;

/// <summary>
/// Readable labels for audit-log change fields. Known fields map explicitly
/// (<c>roleId</c> → "Role"); any other <c>xxxId</c> drops the id suffix, and the
/// rest are humanized (<c>retailRate</c> → "Retail rate").
/// </summary>
public static class AuditFieldLabels
{
    private const string IdSuffix = "Id";

    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["roleId"] = "Role",
        ["storeId"] = "Store",
        ["warehouseId"] = "Warehouse",
        ["userId"] = "User",
        ["staffId"] = "Staff",
        ["customerId"] = "Customer",
        ["supplierId"] = "Supplier",
        ["productId"] = "Product",
        ["categoryId"] = "Category",
        ["accountId"] = "Account",
        ["salesmanId"] = "Salesman",
        ["financialYearId"] = "Financial year",
        ["isActive"] = "Active",
        ["passwordHash"] = "Password",
        ["mrp"] = "MRP",
        ["gstin"] = "GSTIN",
        ["gstRate"] = "GST rate",
        ["hsnCode"] = "HSN code",
        ["upi"] = "UPI",
    };

    public static string For(string? field)
    {
        if (string.IsNullOrWhiteSpace(field)) return string.Empty;
        var f = field.Trim();
        if (Known.TryGetValue(f, out var label)) return label;
        if (f.Length > IdSuffix.Length && f.EndsWith(IdSuffix, StringComparison.Ordinal))
            return TextHumanizer.Humanize(f[..^IdSuffix.Length]);
        return TextHumanizer.Humanize(f);
    }
}
