namespace POS.Client.Helpers;

/// <summary>One quick-filter chip on the Audit Log screen: a label mapped onto the existing category filter.</summary>
/// <param name="Key">Stable id.</param>
/// <param name="Label">Chip text.</param>
/// <param name="Categories">Server <c>AuditCategory</c> values (shared/constants/audit.ts); sent as a CSV <c>category</c> filter.</param>
public sealed record AuditQuickFilter(string Key, string Label, IReadOnlyList<string> Categories)
{
    /// <summary>The <c>category</c> query value (the server accepts a comma-separated list).</summary>
    public string CategoryCsv => string.Join(",", Categories);
}

/// <summary>The chip set and the pure chip -> filter resolution (NF-D10).</summary>
public static class AuditQuickFilters
{
    public static readonly IReadOnlyList<AuditQuickFilter> All = new[]
    {
        new AuditQuickFilter("price",     "Price edits",       new[] { "price" }),
        new AuditQuickFilter("deletion",  "Deletions/Cancels", new[] { "deletion" }),
        new AuditQuickFilter("discount",  "Discounts",         new[] { "discount" }),
        new AuditQuickFilter("cash",      "Cash adjustments",  new[] { "cash" }),
        new AuditQuickFilter("security",  "Logins/Security",   new[] { "auth", "rbac" }),
    };

    /// <summary>
    /// Category filter for a query: an active chip wins; otherwise the combo selection
    /// ("All Categories"/blank = no filter).
    /// </summary>
    public static string? ResolveCategory(AuditQuickFilter? activeChip, string? comboCategory)
    {
        if (activeChip != null) return activeChip.CategoryCsv;
        return string.IsNullOrEmpty(comboCategory) || comboCategory == "All Categories" ? null : comboCategory;
    }
}
