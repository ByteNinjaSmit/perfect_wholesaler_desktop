using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.DTOs;

public class BackendProductWithPricing
{
    [JsonPropertyName("product")]
    public BackendProductDto Product { get; set; } = new();

    [JsonPropertyName("pricing")]
    public BackendPricingDto? Pricing { get; set; }

    // Sellable quantity (quantity minus reserved) sent by GET /products; absent on older servers.
    [JsonPropertyName("stock")]
    public decimal Stock { get; set; }
}

public class BackendProductDto
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("hsn")]
    public string Hsn { get; set; } = string.Empty;

    // Backend sends categoryId as a plain id string or a populated { _id, name } object.
    [JsonPropertyName("categoryId")]
    [JsonConverter(typeof(POS.Client.Helpers.FlexibleStringConverter))]
    public string? CategoryId { get; set; }

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    // Latest selling-price mirror (server now stores these on the product doc).
    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    [JsonPropertyName("reorderLevel")]
    public decimal ReorderLevel { get; set; }

    [JsonPropertyName("isBatchEnabled")]
    public bool IsBatchEnabled { get; set; }

    [JsonPropertyName("localName")]
    public string LocalName { get; set; } = string.Empty;
}

public class BackendCategoryDto
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public class BackendPricingDto
{
    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }
}

public static class ProductMapper
{
    public static Product ToProduct(BackendProductWithPricing dto)
    {
        var gst = dto.Product.GstPercent;
        // Prefer the product-level price mirror; fall back to the pricing doc for older records.
        var mrp = dto.Product.Mrp != 0 ? dto.Product.Mrp : (dto.Pricing?.Mrp ?? 0);
        var retail = dto.Product.RetailRate != 0 ? dto.Product.RetailRate : (dto.Pricing?.RetailRate ?? 0);
        var wholesale = dto.Product.WholesaleRate != 0 ? dto.Product.WholesaleRate : (dto.Pricing?.WholesaleRate ?? 0);
        return new Product
        {
            Id            = dto.Product.Id,
            Name          = dto.Product.Name,
            Barcode       = dto.Product.Barcode,
            HsnCode       = dto.Product.Hsn,
            CategoryId    = dto.Product.CategoryId ?? string.Empty,
            Unit          = string.IsNullOrEmpty(dto.Product.Unit) ? "Pcs" : dto.Product.Unit,
            GstPercent    = gst,
            IsActive      = dto.Product.IsActive,
            ReorderLevel  = dto.Product.ReorderLevel,
            Mrp           = mrp,
            RetailRate    = retail,
            WholesaleRate = wholesale,
            PurchaseRate  = dto.Pricing?.PurchaseRate ?? 0,
            Stock         = (int)Math.Round(dto.Stock, MidpointRounding.AwayFromZero),
            TaxableRate   = gst > 0 && mrp > 0 ? Math.Round(mrp / (1 + gst / 100m), 2) : mrp,
        };
    }

    public static object ToCreateRequest(Product p) => new
    {
        name          = p.Name,
        barcode       = p.Barcode,
        hsn           = p.HsnCode,
        categoryId    = string.IsNullOrWhiteSpace(p.CategoryId) ? null : p.CategoryId,
        unit          = p.Unit,
        gstPercent    = (double)p.GstPercent,
        mrp           = (double)p.Mrp,
        retailRate    = (double)p.RetailRate,
        wholesaleRate = (double)p.WholesaleRate,
        reorderLevel  = (double)p.ReorderLevel,
    };

    public static object ToUpdateRequest(Product p) => new
    {
        name          = p.Name,
        barcode       = p.Barcode,
        hsn           = p.HsnCode,
        categoryId    = string.IsNullOrWhiteSpace(p.CategoryId) ? null : p.CategoryId,
        unit          = p.Unit,
        gstPercent    = (double)p.GstPercent,
        isActive      = p.IsActive,
        mrp           = (double)p.Mrp,
        retailRate    = (double)p.RetailRate,
        wholesaleRate = (double)p.WholesaleRate,
        reorderLevel  = (double)p.ReorderLevel,
    };
}
