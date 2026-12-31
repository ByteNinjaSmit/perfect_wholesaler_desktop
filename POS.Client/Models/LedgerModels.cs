using System.Globalization;
using System.Text.Json.Serialization;
using POS.Client.Helpers;
using POS.Client.Services.Export;

namespace POS.Client.Models;

/// <summary>
/// The detailed account ledger shared by the franchise branch ledger and the party (customer / supplier) ledger.
/// Every figure is computed by the server.
/// </summary>
public abstract class DetailedLedger
{
    [JsonPropertyName("period")]         public LedgerPeriod Period { get; set; } = new();
    [JsonPropertyName("openingBalance")] public decimal OpeningBalance { get; set; }
    [JsonPropertyName("vouchers")]       public List<LedgerVoucher> Vouchers { get; set; } = new();
    [JsonPropertyName("totals")]         public LedgerTotals Totals { get; set; } = new();
    [JsonPropertyName("closingBalance")] public decimal ClosingBalance { get; set; }
}

public class LedgerPeriod
{
    [JsonPropertyName("from")] public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")]   public string To { get; set; } = string.Empty;
}

public class LedgerTotals
{
    [JsonPropertyName("debit")]  public decimal Debit { get; set; }
    [JsonPropertyName("credit")] public decimal Credit { get; set; }
}

/// <summary>One ledger line: a bill or return (with breakup and items), money received / paid, or an adjustment.</summary>
public class LedgerVoucher
{
    // The franchise grid shows balances the way WPF's own "N2" format does.
    private static readonly CultureInfo GridCulture = CultureInfo.GetCultureInfo("en-US");

    [JsonPropertyName("date")]        public string Date { get; set; } = string.Empty;
    [JsonPropertyName("vchType")]     public string VchType { get; set; } = string.Empty;
    [JsonPropertyName("particulars")] public string Particulars { get; set; } = string.Empty;

    [JsonPropertyName("vchNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VchNo { get; set; } = string.Empty;

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("debit")]   public decimal Debit { get; set; }
    [JsonPropertyName("credit")]  public decimal Credit { get; set; }
    [JsonPropertyName("balance")] public decimal Balance { get; set; }
    [JsonPropertyName("breakup")] public List<LedgerBreakupLine>? Breakup { get; set; }
    [JsonPropertyName("items")]   public List<LedgerItem>? Items { get; set; }

    // Party ledger only; the franchise ledger leaves these empty.
    [JsonPropertyName("balanceSide")] public string? BalanceSide { get; set; }
    [JsonPropertyName("method")]      public string? Method { get; set; }
    [JsonPropertyName("accountName")] public string? AccountName { get; set; }
    [JsonPropertyName("paidBy")]      public string? PaidBy { get; set; }
    [JsonPropertyName("sourceType")]  public string? SourceType { get; set; }
    [JsonPropertyName("sourceId")]    public string? SourceId { get; set; }

    [JsonIgnore] public bool HasDetails => Breakup is { Count: > 0 } || Items is { Count: > 0 };
    [JsonIgnore] public string DateText => LedgerDates.Parse(Date)?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? Date;

    [JsonIgnore]
    public string MethodText => Method?.Trim() is not { Length: > 0 } method ? string.Empty
        : method.Equals("upi", StringComparison.OrdinalIgnoreCase) ? "UPI"
        : char.ToUpperInvariant(method[0]) + method[1..];

    /// <summary>"Bank · HDFC Current · by Asha" under the particulars; empty when nothing is known.</summary>
    [JsonIgnore]
    public string PaymentNote => string.Join(" · ", new[]
    {
        MethodText, AccountName?.Trim() ?? string.Empty,
        string.IsNullOrWhiteSpace(PaidBy) ? string.Empty : $"by {PaidBy.Trim()}",
    }.Where(p => p.Length > 0));

    /// <summary>The balance as shown: with "Dr" / "Cr" (Indian grouping) when the side is known.</summary>
    [JsonIgnore]
    public string BalanceText => string.IsNullOrEmpty(BalanceSide)
        ? Balance.ToString("N2", GridCulture)
        : $"{Math.Abs(Balance).ToString("N2", ExportFormatting.Indian)} {BalanceSide}";
}

public class LedgerBreakupLine
{
    [JsonPropertyName("label")]  public string Label { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("side")]   public string Side { get; set; } = string.Empty;
}

public class LedgerItem
{
    [JsonPropertyName("name")]            public string Name { get; set; } = string.Empty;
    [JsonPropertyName("qty")]             public decimal Qty { get; set; }
    [JsonPropertyName("freeQty")]         public decimal FreeQty { get; set; }
    [JsonPropertyName("unit")]            public string? Unit { get; set; }
    [JsonPropertyName("rate")]            public decimal Rate { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("taxPercent")]      public decimal TaxPercent { get; set; }
    [JsonPropertyName("taxAmount")]       public decimal TaxAmount { get; set; }
    [JsonPropertyName("value")]           public decimal Value { get; set; }
    [JsonPropertyName("description")]     public string? Description { get; set; }

    [JsonIgnore]
    public string QuantityText
    {
        get
        {
            var text = $"{Qty:0.##} {Unit}".TrimEnd();
            return FreeQty > 0 ? $"{text} + {FreeQty:0.##} free" : text;
        }
    }
}

/// <summary>Server dates arrive as "yyyy-MM-dd" or a full instant; both are read as the IST calendar day.</summary>
internal static class LedgerDates
{
    private static readonly TimeSpan IstOffset = new(5, 30, 0);

    public static DateTime? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return day;
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant)
            ? instant.ToOffset(IstOffset).Date
            : null;
    }
}
