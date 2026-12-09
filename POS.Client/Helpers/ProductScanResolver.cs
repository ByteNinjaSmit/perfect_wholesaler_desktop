using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Helpers;

/// <summary>
/// Single implementation of the "scan / Enter" product-pick rule shared by every entry screen:
/// an exact barcode hit (trimmed, case-insensitive) or a single result is added immediately; a
/// dropdown/list is only needed when there are several non-exact hits.
/// </summary>
public static class ProductScanResolver
{
    /// <summary>Hits requested when searching inventory for a scan.</summary>
    public const int ScanSearchLimit = 10;

    /// <summary>Barcode comparison: trimmed, OrdinalIgnoreCase. Empty values never match.</summary>
    public static bool BarcodeEquals(string? barcode, string? query)
    {
        var a = barcode?.Trim();
        var b = query?.Trim();
        return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
            && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The result whose barcode equals the query, or null.</summary>
    public static T? FindExact<T>(IEnumerable<T> results, string? query, Func<T, string?> barcodeOf) where T : class
        => results.FirstOrDefault(r => BarcodeEquals(barcodeOf(r), query));

    /// <summary>
    /// Exact barcode hit if there is one, otherwise the only result when there is exactly one,
    /// otherwise null (caller shows the list so the user picks).
    /// </summary>
    public static T? PickExactOrSingle<T>(IReadOnlyList<T> results, string? query, Func<T, string?> barcodeOf) where T : class
    {
        var exact = FindExact(results, query, barcodeOf);
        if (exact != null) return exact;
        return results.Count == 1 ? results[0] : null;
    }

    /// <summary>Barcode starts with the typed code (trimmed, case-insensitive). Empty values never match.</summary>
    public static bool BarcodeStartsWith(string? barcode, string? query)
    {
        var a = barcode?.Trim();
        var b = query?.Trim();
        return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
            && a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Orders search hits so the intended one is first: exact barcode, barcode prefix, name prefix,
    /// barcode contains, then everything else. Stable within a rank (server order is kept). A contains-search
    /// alone ranks by position in the database, so a scan could land on a different product.
    /// </summary>
    public static List<T> RankByQuery<T>(IEnumerable<T> results, string? query, Func<T, string?> barcodeOf, Func<T, string?> nameOf)
    {
        var q = query?.Trim();
        int Rank(T r)
        {
            if (BarcodeEquals(barcodeOf(r), q)) return 0;
            if (BarcodeStartsWith(barcodeOf(r), q)) return 1;
            if (!string.IsNullOrEmpty(q) && (nameOf(r)?.Trim().StartsWith(q, StringComparison.OrdinalIgnoreCase) ?? false)) return 2;
            if (!string.IsNullOrEmpty(q) && (barcodeOf(r)?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)) return 3;
            return 4;
        }
        return results.OrderBy(Rank).ToList();
    }

    /// <summary>
    /// Exact-barcode lookup against WAREHOUSE stock: confirms the product through
    /// <c>GET /products/barcode/:barcode</c> (true exact match, no partial-search ranking), then
    /// returns that product's warehouse inventory row. Null when the barcode is unknown or the
    /// product has no warehouse stock row.
    /// </summary>
    public static async Task<InventoryItem?> FindWarehouseItemByBarcodeAsync(
        IProductService products, IInventoryService inventory, string query, CancellationToken ct = default)
    {
        var code = query?.Trim();
        if (string.IsNullOrEmpty(code)) return null;

        var product = await products.GetByBarcodeAsync(code);
        if (product == null || string.IsNullOrEmpty(product.Id)) return null;
        ct.ThrowIfCancellationRequested();

        // The inventory search is partial, so look the row up by barcode first, then by name,
        // and always match on the product id (never on list position).
        foreach (var term in new[] { product.Barcode, product.Name })
        {
            if (string.IsNullOrWhiteSpace(term)) continue;
            var page = await inventory.GetInventoryAsync(warehouse: true, search: term, page: 1, limit: ScanSearchLimit);
            ct.ThrowIfCancellationRequested();
            var hit = page.Items.FirstOrDefault(i => i.Product?.Id == product.Id);
            if (hit != null) return hit;
        }
        return null;
    }
}
