using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ════════════════════════════════════════════════════════════════════════
// Branch statement (receivable ledger) — GET /franchise-sales/branches/:storeId/statement
// ════════════════════════════════════════════════════════════════════════

/// <summary>Server vocabulary for a statement row type.</summary>
public static class BranchStatementRowTypes
{
    public const string Sale = "sale";
    public const string Payment = "payment";
    public const string Adjustment = "adjustment";
    /// <summary>The branch's dues from before this software (debit; credit when it is an advance).</summary>
    public const string OldBalance = "old-balance";

    public const string SaleLabel = "Sale Bill";
    public const string PaymentLabel = "Payment Received";
    public const string AdjustmentLabel = "Adjustment";
    public const string OldBalanceLabel = "Old Balance";

    public static string Label(string? type) => type?.ToLowerInvariant() switch
    {
        Sale => SaleLabel,
        Payment => PaymentLabel,
        Adjustment => AdjustmentLabel,
        OldBalance => OldBalanceLabel,
        _ => type ?? string.Empty,
    };
}

/// <summary>One ledger line: a bill (debit) or a payment received / adjustment (credit). Balance = previous + debit - credit.</summary>
public class FranchiseBranchStatementRow
{
    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime Date { get; set; }

    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;

    [JsonPropertyName("billId")] [JsonConverter(typeof(FlexibleStringConverter))] public string BillId { get; set; } = string.Empty;
    [JsonPropertyName("billNo")] [JsonConverter(typeof(FlexibleStringConverter))] public string BillNo { get; set; } = string.Empty;
    [JsonPropertyName("ref")]    [JsonConverter(typeof(FlexibleStringConverter))] public string RefNo  { get; set; } = string.Empty;

    [JsonPropertyName("particulars")] public string Particulars { get; set; } = string.Empty;
    [JsonPropertyName("debit")]       public decimal Debit      { get; set; }
    [JsonPropertyName("credit")]      public decimal Credit     { get; set; }
    [JsonPropertyName("balance")]     public decimal Balance    { get; set; }

    [JsonPropertyName("itemCount")]   public int?    ItemCount   { get; set; }
    [JsonPropertyName("totalQty")]    public decimal? TotalQty   { get; set; }
    [JsonPropertyName("method")]      public string  Method      { get; set; } = string.Empty;
    [JsonPropertyName("accountName")] public string  AccountName { get; set; } = string.Empty;
    [JsonPropertyName("accountType")] public string  AccountType { get; set; } = string.Empty;
    [JsonPropertyName("receivedBy")]  public string  ReceivedBy  { get; set; } = string.Empty;
    [JsonPropertyName("paymentKind")] public string  PaymentKind { get; set; } = string.Empty;
    [JsonPropertyName("note")]        public string  Note        { get; set; } = string.Empty;

    [JsonIgnore] public string TypeLabel => BranchStatementRowTypes.Label(Type);
    [JsonIgnore] public bool IsPayment => string.Equals(Type, BranchStatementRowTypes.Payment, StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsSale => string.Equals(Type, BranchStatementRowTypes.Sale, StringComparison.OrdinalIgnoreCase);

    /// <summary>Cash / UPI / Bank for payments; empty for bills.</summary>
    [JsonIgnore] public string MethodLabel => PaymentHistoryLabels.Method(string.IsNullOrWhiteSpace(Method) ? AccountType : Method);

    /// <summary>"Paid at billing" / "Settlement" (+ ledger note) for payments; "N items / qty" for bills.</summary>
    [JsonIgnore]
    public string Detail
    {
        get
        {
            if (IsPayment)
            {
                var kind = string.Equals(PaymentKind, FranchisePaymentLegKinds.Settlement, StringComparison.OrdinalIgnoreCase)
                    ? FranchisePaymentLegKinds.SettlementLabel : FranchisePaymentLegKinds.AtBillLabel;
                return string.IsNullOrWhiteSpace(Note) ? kind : $"{kind} — {Note}";
            }
            if (IsSale && ItemCount.HasValue)
                return TotalQty.HasValue ? $"{ItemCount} items, qty {TotalQty:0.##}" : $"{ItemCount} items";
            return Note;
        }
    }
}

public class FranchiseBranchStatementPeriod
{
    [JsonPropertyName("from")]          public string From          { get; set; } = string.Empty;
    [JsonPropertyName("to")]            public string To            { get; set; } = string.Empty;
    [JsonPropertyName("financialYear")] public string FinancialYear { get; set; } = string.Empty;
}

public class FranchiseBranchStatementTotals
{
    [JsonPropertyName("debit")]    public decimal Debit    { get; set; }
    [JsonPropertyName("credit")]   public decimal Credit   { get; set; }
    [JsonPropertyName("bills")]    public int     Bills    { get; set; }
    [JsonPropertyName("payments")] public int     Payments { get; set; }
}

/// <summary>Response of GET /franchise-sales/branches/:storeId/statement.</summary>
public class FranchiseBranchStatement
{
    [JsonPropertyName("store")]    public FranchiseBranchRef Store { get; set; } = new();
    [JsonPropertyName("period")]   public FranchiseBranchStatementPeriod Period { get; set; } = new();
    [JsonPropertyName("opening")]  public decimal Opening { get; set; }
    [JsonPropertyName("totals")]   public FranchiseBranchStatementTotals Totals { get; set; } = new();
    [JsonPropertyName("closing")]  public decimal Closing { get; set; }
    [JsonPropertyName("rows")]     public List<FranchiseBranchStatementRow> Rows { get; set; } = new();

    /// <summary>FY-wide sales / received / outstanding — the numbers of the Branch Accounts grid row.</summary>
    [JsonPropertyName("fyTotals")] public FranchiseBranchTotals FyTotals { get; set; } = new();
}
