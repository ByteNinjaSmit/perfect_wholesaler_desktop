using System.Globalization;
using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>Response of <c>GET /franchise-sales/branches/:storeId/ledger</c>. Every figure is computed by the server.</summary>
public class FranchiseLedger
{
    [JsonPropertyName("party")]          public FranchiseLedgerParty Party { get; set; } = new();
    [JsonPropertyName("period")]         public FranchiseLedgerPeriod Period { get; set; } = new();
    [JsonPropertyName("openingBalance")] public decimal OpeningBalance { get; set; }
    [JsonPropertyName("vouchers")]       public List<FranchiseLedgerVoucher> Vouchers { get; set; } = new();
    [JsonPropertyName("totals")]         public FranchiseLedgerTotals Totals { get; set; } = new();
    [JsonPropertyName("closingBalance")] public decimal ClosingBalance { get; set; }
}

public class FranchiseLedgerParty
{
    [JsonPropertyName("storeId")] public string StoreId { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("group")]   public string Group { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string? Mobile { get; set; }
}

public class FranchiseLedgerPeriod
{
    [JsonPropertyName("from")] public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")]   public string To { get; set; } = string.Empty;
}

public class FranchiseLedgerTotals
{
    [JsonPropertyName("debit")]  public decimal Debit { get; set; }
    [JsonPropertyName("credit")] public decimal Credit { get; set; }
}

/// <summary>One ledger line: a sale (with breakup and items), a receipt or a journal adjustment.</summary>
public class FranchiseLedgerVoucher
{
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
    [JsonPropertyName("breakup")] public List<FranchiseLedgerBreakupLine>? Breakup { get; set; }
    [JsonPropertyName("items")]   public List<FranchiseLedgerItem>? Items { get; set; }

    [JsonIgnore] public bool HasDetails => Breakup is { Count: > 0 } || Items is { Count: > 0 };
    [JsonIgnore] public string DateText => LedgerDates.Parse(Date)?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? Date;
}

public class FranchiseLedgerBreakupLine
{
    [JsonPropertyName("label")]  public string Label { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("side")]   public string Side { get; set; } = string.Empty;
}

public class FranchiseLedgerItem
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

/// <summary>
/// The branch's balance from before this software (<c>/opening-balance</c>): positive = the branch owes head office,
/// negative = an advance from the branch.
/// </summary>
public class FranchiseOpeningBalance
{
    public const int NoteMaxLength = 200;
    public const string AmountMessage = "Enter the amount as a number (0 or more, at most 2 decimals).";
    public const string DateMessage = "Choose the as-of date.";
    public const string FutureDateMessage = "The as-of date cannot be in the future.";
    public const string ReceivedCaption = "Already received: ₹ ";

    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("asOf")]   public string? AsOf { get; set; }
    [JsonPropertyName("note")]   public string? Note { get; set; }

    [JsonIgnore] public DateTime? AsOfDate => LedgerDates.Parse(AsOf);

    /// <summary>Money already received against this old balance. Server-computed: read only, never sent back.</summary>
    [JsonIgnore] public decimal Received { get; set; }

    /// <summary>Read side of <see cref="Received"/>: a set-only property is deserialised but never serialised.</summary>
    [JsonPropertyName("received")] public decimal ReceivedFromServer { set => Received = value; }

    /// <summary>"Already received: ₹ x" for the entry dialog; empty while nothing was received.</summary>
    [JsonIgnore] public string ReceivedText => Received > 0m ? $"{ReceivedCaption}{Received:N2}" : string.Empty;

    /// <summary>Validates the dialog input; the sign comes from the "who owes whom" choice, never from typing a minus.</summary>
    public static bool TryCreate(string? amountText, bool isAdvance, DateTime? asOf, string? note, DateTime today,
        out FranchiseOpeningBalance result, out string error)
    {
        result = new FranchiseOpeningBalance();
        error = string.Empty;
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands
                                    | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(amountText, styles, CultureInfo.InvariantCulture, out var amount)
            || decimal.Round(amount, 2) != amount)
        {
            error = AmountMessage;
            return false;
        }
        if (asOf is not { } date) { error = DateMessage; return false; }
        if (date.Date > today.Date) { error = FutureDateMessage; return false; }

        result.Amount = isAdvance && amount != 0 ? -amount : amount;
        result.AsOf = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        result.Note = (note ?? string.Empty).Trim();
        return true;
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
