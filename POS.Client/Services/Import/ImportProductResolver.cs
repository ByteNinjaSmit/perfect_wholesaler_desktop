using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Import;

/// <summary>
/// Matches an import row to an EXISTING active product: barcode first, then exact product name.
/// Never creates products. Lookups are cached, so use one instance per import run.
/// </summary>
public sealed class ImportProductResolver
{
    private readonly IProductService _products;
    private readonly Dictionary<string, Product?> _byBarcode = new(StringComparer.OrdinalIgnoreCase);

    public ImportProductResolver(IProductService products) => _products = products;

    /// <summary>The product, or null with the reason it could not be matched (lookup failures included).</summary>
    public async Task<(Product? Product, string? Problem)> ResolveAsync(string? barcode, string? name)
    {
        try
        {
            return await LookupAsync(barcode, name);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return (null, $"Product lookup failed ({ex.Message}).");
        }
    }

    private async Task<(Product? Product, string? Problem)> LookupAsync(string? barcode, string? name)
    {
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            if (!_byBarcode.TryGetValue(barcode, out var byCode))
            {
                byCode = await _products.GetByBarcodeAsync(barcode);
                _byBarcode[barcode] = byCode;
            }
            if (byCode != null) return Accept(byCode);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var matches = await _products.SearchAsync(name);
            var exact = matches.Where(p => string.Equals(p.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count == 1) return Accept(exact[0]);
            if (exact.Count > 1) return (null, $"Product name \"{name}\" matches {exact.Count} products; use the Barcode column.");
        }

        var what = !string.IsNullOrWhiteSpace(barcode) ? $"barcode \"{barcode}\"" : $"name \"{name}\"";
        return (null, $"No existing product found for {what}. Products are not created by import.");
    }

    private static (Product? Product, string? Problem) Accept(Product product)
        => product.IsActive ? (product, null) : (null, $"Product \"{product.Name}\" is inactive.");
}
