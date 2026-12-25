using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>One row of a product's history: a stock movement or a price change.</summary>
public class ProductHistoryEntry
{
    private const string WhenFormat = "dd MMM yyyy, hh:mm tt";

    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("at")] public DateTime At { get; set; }
    [JsonPropertyName("action")] public string Action { get; set; } = string.Empty;
    [JsonPropertyName("referenceType")] public string ReferenceType { get; set; } = string.Empty;
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("by")] public string By { get; set; } = string.Empty;
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
    [JsonPropertyName("qtyChange")] public decimal QtyChange { get; set; }
    [JsonPropertyName("beforeQty")] public decimal BeforeQty { get; set; }
    [JsonPropertyName("afterQty")] public decimal AfterQty { get; set; }
    [JsonPropertyName("rates")] public ProductHistoryRates? Rates { get; set; }
    [JsonPropertyName("changes")] public List<ProductPriceChange> Changes { get; set; } = new();
    [JsonPropertyName("created")] public bool Created { get; set; }

    [JsonIgnore] public bool IsPrice => Kind == ProductHistoryConstants.KindPrice;
    [JsonIgnore] private bool IsReservation => ProductHistoryConstants.IsReservation(Action);

    [JsonIgnore]
    public string Title => IsPrice
        ? ProductHistoryConstants.PriceTitle(Action, ReferenceType, Created)
        : ProductHistoryConstants.StockTitle(Action, ReferenceType, QtyChange);

    [JsonIgnore]
    public string Color => IsPrice ? ProductHistoryConstants.PriceColor
        : IsReservation || QtyChange == 0 ? ProductHistoryConstants.NeutralColor
        : QtyChange > 0 ? ProductHistoryConstants.AddedColor : ProductHistoryConstants.ReducedColor;

    /// <summary>"+20" / "-3"; a reservation shows the plain quantity.</summary>
    [JsonIgnore]
    public string QtyText => IsPrice ? string.Empty
        : IsReservation ? $"{Math.Abs(QtyChange):0.###}"
        : $"{QtyChange:+0.###;-0.###;0}";

    [JsonIgnore] public string StockText => IsPrice || IsReservation ? string.Empty : $"Stock {BeforeQty:0.###} → {AfterQty:0.###}";

    /// <summary>The prices the stock was entered with.</summary>
    [JsonIgnore] public string RatesText => Rates?.Display ?? string.Empty;

    [JsonIgnore]
    public string ChangesText => !IsPrice ? string.Empty
        : Changes.Count > 0 ? string.Join("\n", Changes.Select(c => c.Display))
        : "No prices entered";

    [JsonIgnore]
    public string Footer
    {
        get
        {
            var parts = new List<string> { IstDateTime.Format(At, WhenFormat) };
            if (!string.IsNullOrWhiteSpace(RefNo)) parts.Add($"No. {RefNo}");
            if (!string.IsNullOrWhiteSpace(By)) parts.Add($"by {By}");
            return string.Join("  ·  ", parts);
        }
    }

    [JsonIgnore] public string NoteText => string.IsNullOrWhiteSpace(Note) ? string.Empty : Note.Trim();
}

/// <summary>Rates of received stock; the server leaves out those the user may not see.</summary>
public class ProductHistoryRates
{
    [JsonPropertyName("purchaseRate")] public decimal? PurchaseRate { get; set; }
    [JsonPropertyName("mrp")] public decimal? Mrp { get; set; }
    [JsonPropertyName("retailRate")] public decimal? RetailRate { get; set; }
    [JsonPropertyName("wholesaleRate")] public decimal? WholesaleRate { get; set; }

    [JsonIgnore]
    public string Display => string.Join("  ·  ", new[]
        {
            ("purchaseRate", PurchaseRate), ("wholesaleRate", WholesaleRate),
            ("retailRate", RetailRate), ("mrp", Mrp),
        }
        .Where(r => r.Item2 > 0)
        .Select(r => $"{ProductHistoryConstants.RateLabel(r.Item1)} ₹{r.Item2:0.##}"));
}

public class ProductPriceChange
{
    [JsonPropertyName("field")] public string Field { get; set; } = string.Empty;
    [JsonPropertyName("before")] public decimal? Before { get; set; }
    [JsonPropertyName("after")] public decimal? After { get; set; }

    [JsonIgnore]
    public string Display => Before is > 0
        ? $"{ProductHistoryConstants.RateLabel(Field)}: ₹{Before:0.##} → ₹{After ?? 0:0.##}"
        : $"{ProductHistoryConstants.RateLabel(Field)}: ₹{After ?? 0:0.##}";
}
