using System.Globalization;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Services.Export;

namespace POS.Client.Models;

// ── Server DTOs (GET /search) ────────────────────────────────────────────────

public sealed class SearchProductHit
{
    [JsonPropertyName("id")]      public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
}

/// <summary><see cref="Id"/> is a SaleCustomer id (the same id the Party Statement route accepts).</summary>
public sealed class SearchCustomerHit
{
    [JsonPropertyName("id")]     public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")]   public string Name { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string? Mobile { get; set; }
}

/// <summary>A sale or purchase bill hit (both share one shape).</summary>
public sealed class SearchDocumentHit
{
    [JsonPropertyName("id")]        public string Id { get; set; } = string.Empty;
    [JsonPropertyName("refNo")]     public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("partyName")] public string? PartyName { get; set; }
    [JsonPropertyName("amount")]    public decimal Amount { get; set; }
    [JsonPropertyName("date")]      public DateTime? Date { get; set; }
}

public sealed class GlobalSearchResponse
{
    [JsonPropertyName("products")]  public List<SearchProductHit> Products { get; set; } = new();
    [JsonPropertyName("customers")] public List<SearchCustomerHit> Customers { get; set; } = new();
    [JsonPropertyName("sales")]     public List<SearchDocumentHit> Sales { get; set; } = new();
    [JsonPropertyName("purchases")] public List<SearchDocumentHit> Purchases { get; set; } = new();
}

// ── Unified dropdown row ─────────────────────────────────────────────────────

/// <summary>
/// One row of the quick-search dropdown. <see cref="SectionLabel"/> groups the list;
/// <see cref="LookupText"/> is what the target screen is pre-filtered with, when it supports that.
/// </summary>
public sealed class GlobalSearchResultItem
{
    public GlobalSearchKind Kind { get; init; }
    public string Id { get; init; } = string.Empty;
    public string SectionLabel { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string LookupText { get; init; } = string.Empty;
    public string Mobile { get; init; } = string.Empty;

    public bool HasSubtitle => Subtitle.Length > 0;

    public static GlobalSearchResultItem From(SearchProductHit p) => new()
    {
        Kind = GlobalSearchKind.Product,
        Id = p.Id,
        SectionLabel = GlobalSearchConstants.ProductsSection,
        Icon = GlobalSearchConstants.ProductIcon,
        Title = p.Name,
        Subtitle = p.Barcode ?? string.Empty,
        LookupText = string.IsNullOrWhiteSpace(p.Barcode) ? p.Name : p.Barcode!,
    };

    public static GlobalSearchResultItem From(SearchCustomerHit c) => new()
    {
        Kind = GlobalSearchKind.Customer,
        Id = c.Id,
        SectionLabel = GlobalSearchConstants.CustomersSection,
        Icon = GlobalSearchConstants.CustomerIcon,
        Title = c.Name,
        Subtitle = c.Mobile ?? string.Empty,
        LookupText = c.Name,
        Mobile = c.Mobile ?? string.Empty,
    };

    public static GlobalSearchResultItem FromSale(SearchDocumentHit d) =>
        FromDocument(d, GlobalSearchKind.Sale, GlobalSearchConstants.SalesSection, GlobalSearchConstants.SaleIcon);

    public static GlobalSearchResultItem FromPurchase(SearchDocumentHit d) =>
        FromDocument(d, GlobalSearchKind.Purchase, GlobalSearchConstants.PurchasesSection, GlobalSearchConstants.PurchaseIcon);

    private static GlobalSearchResultItem FromDocument(SearchDocumentHit d, GlobalSearchKind kind, string section, string icon)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(d.PartyName)) parts.Add(d.PartyName!.Trim());
        parts.Add(ExportFormatting.FormatInr(d.Amount));
        if (d.Date is { } date)
            parts.Add(date.ToString(GlobalSearchConstants.DateDisplayFormat, CultureInfo.InvariantCulture));

        return new GlobalSearchResultItem
        {
            Kind = kind,
            Id = d.Id,
            SectionLabel = section,
            Icon = icon,
            Title = d.RefNo,
            Subtitle = string.Join(GlobalSearchConstants.SubtitleSeparator, parts),
            LookupText = d.RefNo,
        };
    }

    /// <summary>Flattens a server response into display order: Products, Customers, Sales, Purchases.</summary>
    public static List<GlobalSearchResultItem> Flatten(GlobalSearchResponse r)
    {
        var items = new List<GlobalSearchResultItem>();
        items.AddRange(r.Products.Select(From));
        items.AddRange(r.Customers.Select(From));
        items.AddRange(r.Sales.Select(FromSale));
        items.AddRange(r.Purchases.Select(FromPurchase));
        return items;
    }
}
