using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ════════════════════════════════════════════════════════════════════════
// Franchise "Branch Accounts" report — GET /franchise-sales/accounts, plus the
// per-bill payment legs returned inside GET /franchise-sales/:id.
// ════════════════════════════════════════════════════════════════════════

/// <summary>Server vocabulary for how a payment leg was captured.</summary>
public static class FranchisePaymentLegKinds
{
    public const string AtBill = "at-bill";
    public const string Settlement = "settlement";
    /// <summary>Supplier payments only: money advanced to the supplier before any bill.</summary>
    public const string Advance = "advance";

    public const string AtBillLabel = "Paid at billing";
    public const string SettlementLabel = "Settlement";
    public const string AdvanceLabel = "Advance";
}

/// <summary>Cash &amp; Bank account kinds the server reports on a receipt.</summary>
public static class FranchiseAccountTypes
{
    public const string Cash = "cash";
    public const string Bank = "bank";
    public const string Upi = "upi";

    /// <summary>Display label: "UPI" in capitals, others capitalised ("Cash", "Bank").</summary>
    public static string Label(string? accountType) =>
        string.IsNullOrWhiteSpace(accountType) ? string.Empty
        : string.Equals(accountType, Upi, StringComparison.OrdinalIgnoreCase) ? "UPI"
        : char.ToUpperInvariant(accountType[0]) + accountType[1..].ToLowerInvariant();
}

/// <summary>Pure money maths shared by the Branch Accounts screen (kept UI-free so it is unit-testable).</summary>
public static class FranchiseAccountMath
{
    /// <summary>Outstanding on a bill: never negative, and nothing is owed on a cancelled bill.</summary>
    public static decimal Due(decimal grandTotal, decimal paid, string? status) =>
        string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase)
            ? 0m
            : Math.Max(0m, decimal.Round(grandTotal - paid, 2));

    /// <summary>Share of <paramref name="total"/> (0-100). Zero when nothing was received.</summary>
    public static decimal Percent(decimal amount, decimal total) =>
        total > 0m ? decimal.Round(amount / total * 100m, 1) : 0m;
}

/// <summary>Grand totals across every branch of the filtered set.</summary>
public class FranchiseAccountTotals
{
    [JsonPropertyName("bills")]          public int     Bills          { get; set; }
    /// <summary>Dues from before this software (franchise branches only; 0 on every other report).</summary>
    [JsonPropertyName("oldBalance")]     public decimal OldBalance     { get; set; }
    [JsonPropertyName("sales")]          public decimal Sales          { get; set; }
    [JsonPropertyName("received")]       public decimal Received       { get; set; }
    [JsonPropertyName("outstanding")]    public decimal Outstanding    { get; set; }
    [JsonPropertyName("cashReceived")]   public decimal CashReceived   { get; set; }
    [JsonPropertyName("bankReceived")]   public decimal BankReceived   { get; set; }
    [JsonPropertyName("upiReceived")]    public decimal UpiReceived    { get; set; }
}

/// <summary>Money a branch paid into one Cash &amp; Bank account (or an unlinked legacy bucket).</summary>
public class FranchiseAccountReceipt
{
    /// <summary>Null for synthetic rows (e.g. "Cash (default)") = money not linked to an account.</summary>
    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("accountName")] public string AccountName { get; set; } = string.Empty;
    [JsonPropertyName("accountType")] public string AccountType { get; set; } = string.Empty;   // cash | bank | upi
    [JsonPropertyName("method")]      public string Method      { get; set; } = string.Empty;
    [JsonPropertyName("amount")]      public decimal Amount     { get; set; }
    [JsonPropertyName("payments")]    public int     Payments   { get; set; }

    [JsonIgnore] public string AccountTypeLabel => FranchiseAccountTypes.Label(AccountType);

    /// <summary>Share of the branch's received money (0-100); filled by the owning branch after load.</summary>
    [JsonIgnore] public decimal PercentOfReceived { get; set; }
}

/// <summary>
/// One row of an accounts report (franchise branch, warehouse customer): sales, money received, outstanding and
/// which Cash &amp; Bank accounts received it. Shared by the Franchise and Warehouse sale lists so the accounts panel,
/// the Cash/Bank/UPI split and the export columns exist once.
/// </summary>
public abstract class AccountGroupRow : IJsonOnDeserialized
{
    /// <summary>Stable identity of the group (store id / customer mobile or id) — used to keep the selection across reloads.</summary>
    [JsonIgnore] public abstract string GroupKey { get; }

    /// <summary>Name shown in the first grid column (branch / customer).</summary>
    [JsonIgnore] public abstract string DisplayName { get; }

    [JsonPropertyName("bills")]       public int     Bills       { get; set; }
    /// <summary>Dues from before this software (franchise branches only; 0 on every other report).</summary>
    [JsonPropertyName("oldBalance")]  public decimal OldBalance  { get; set; }
    [JsonPropertyName("sales")]       public decimal Sales       { get; set; }
    [JsonPropertyName("received")]    public decimal Received    { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }

    [JsonPropertyName("lastBillDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastBillDate { get; set; }

    [JsonPropertyName("lastPaymentDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastPaymentDate { get; set; }

    [JsonPropertyName("byAccount")]
    public List<FranchiseAccountReceipt> ByAccount { get; set; } = new();

    [JsonIgnore] public virtual bool HasOutstanding => Outstanding > 0m;
    /// <summary>True when the row offers "Receive": by default only while something is outstanding.</summary>
    [JsonIgnore] public virtual bool CanReceiveRow => HasOutstanding;
    [JsonIgnore] public bool HasReceipts => ByAccount.Count > 0;

    [JsonIgnore] public decimal CashReceived => ReceivedBy(FranchiseAccountTypes.Cash);
    [JsonIgnore] public decimal BankReceived => ReceivedBy(FranchiseAccountTypes.Bank);
    [JsonIgnore] public decimal UpiReceived  => ReceivedBy(FranchiseAccountTypes.Upi);

    private decimal ReceivedBy(string accountType) => ByAccount
        .Where(a => string.Equals(a.AccountType, accountType, StringComparison.OrdinalIgnoreCase))
        .Sum(a => a.Amount);

    void IJsonOnDeserialized.OnDeserialized() => ApplyShares();

    /// <summary>Computes each account's % of the group's received money (falls back to the sum of the rows).</summary>
    public void ApplyShares()
    {
        var total = Received > 0m ? Received : ByAccount.Sum(a => a.Amount);
        foreach (var account in ByAccount)
            account.PercentOfReceived = FranchiseAccountMath.Percent(account.Amount, total);
    }
}

/// <summary>One branch (franchise store) row of the Branch Accounts report.</summary>
public class FranchiseBranchAccount : AccountGroupRow
{
    [JsonPropertyName("storeId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("storeName")]   public string  StoreName   { get; set; } = string.Empty;

    [JsonIgnore] public override string GroupKey => StoreId;
    [JsonIgnore] public override string DisplayName => StoreName;
    /// <summary>A branch with nothing outstanding can still have dues to enter (its old balance), so Receive always shows.</summary>
    [JsonIgnore] public override bool CanReceiveRow => true;
}

/// <summary>Response of GET /franchise-sales/accounts.</summary>
public class FranchiseAccountsReport
{
    [JsonPropertyName("totals")]   public FranchiseAccountTotals Totals { get; set; } = new();
    [JsonPropertyName("branches")] public List<FranchiseBranchAccount> Branches { get; set; } = new();
}

/// <summary>One payment received against a franchise bill (at billing time or a later settlement).</summary>
public class FranchisePaymentLeg
{
    /// <summary>Null for the "Earlier supplier settlement" line, whose date was never recorded.</summary>
    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("method")] public string Method { get; set; } = string.Empty;

    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("accountName")] public string AccountName { get; set; } = string.Empty;
    [JsonPropertyName("accountType")] public string AccountType { get; set; } = string.Empty;
    [JsonPropertyName("amount")]      public decimal Amount     { get; set; }
    [JsonPropertyName("kind")]        public string Kind        { get; set; } = FranchisePaymentLegKinds.AtBill;

    /// <summary>Who took the money (ledger user); empty for synthetic / legacy legs.</summary>
    [JsonPropertyName("receivedBy")]  public string ReceivedBy  { get; set; } = string.Empty;

    /// <summary>Ledger note of the receipt (e.g. the franchise settlement marker); empty when none.</summary>
    [JsonPropertyName("note")]        public string Note        { get; set; } = string.Empty;

    [JsonIgnore] public string AccountTypeLabel => FranchiseAccountTypes.Label(AccountType);

    /// <summary>Tender label used by the payment history: Cash / UPI / Bank / Card (falls back to the account kind).</summary>
    [JsonIgnore]
    public string MethodLabel => PaymentHistoryLabels.Method(string.IsNullOrWhiteSpace(Method) ? AccountType : Method);

    /// <summary>"Paid at billing" / "Settlement", followed by the ledger note when there is one.</summary>
    [JsonIgnore]
    public string KindNote => string.IsNullOrWhiteSpace(Note) ? KindLabel : $"{KindLabel} — {Note}";

    [JsonIgnore]
    public string KindLabel =>
        string.Equals(Kind, FranchisePaymentLegKinds.Settlement, StringComparison.OrdinalIgnoreCase) ? FranchisePaymentLegKinds.SettlementLabel
        : string.Equals(Kind, FranchisePaymentLegKinds.Advance, StringComparison.OrdinalIgnoreCase) ? FranchisePaymentLegKinds.AdvanceLabel
        : FranchisePaymentLegKinds.AtBillLabel;
}

// ════════════════════════════════════════════════════════════════════════
// "Receive from branch" dialog — GET /franchise-sales/branches/:storeId/account
// and POST /franchise-sales/branches/:storeId/settle.
// ════════════════════════════════════════════════════════════════════════

/// <summary>Branch header numbers (sales / received / outstanding) of the receive dialog.</summary>
public class FranchiseBranchTotals
{
    [JsonPropertyName("bills")]       public int     Bills       { get; set; }
    [JsonPropertyName("oldBalance")]  public decimal OldBalance  { get; set; }
    [JsonPropertyName("sales")]       public decimal Sales       { get; set; }
    [JsonPropertyName("received")]    public decimal Received    { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
}

public class FranchiseBranchRef
{
    [JsonPropertyName("id")]   [JsonConverter(typeof(FlexibleStringConverter))] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
}

/// <summary>One unpaid franchise bill of the branch (the order a receipt is applied in: oldest first).</summary>
public class FranchiseOutstandingBill
{
    [JsonPropertyName("id")]     [JsonConverter(typeof(FlexibleStringConverter))] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("billNo")] [JsonConverter(typeof(FlexibleStringConverter))] public string BillNo { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime BillDate { get; set; } = DateTime.Now;

    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("paid")]  public decimal Paid  { get; set; }
    [JsonPropertyName("due")]   public decimal Due   { get; set; }
}

/// <summary>A payment leg of the branch history: the bill it belongs to plus the shared leg fields.</summary>
public class FranchiseBranchPayment : FranchisePaymentLeg
{
    [JsonPropertyName("billId")]  [JsonConverter(typeof(FlexibleStringConverter))] public string BillId { get; set; } = string.Empty;
    [JsonPropertyName("billNo")]  [JsonConverter(typeof(FlexibleStringConverter))] public string BillNo { get; set; } = string.Empty;
}

/// <summary>Response of GET /franchise-sales/branches/:storeId/account.</summary>
public class FranchiseBranchAccountDetail
{
    [JsonPropertyName("store")]           public FranchiseBranchRef Store { get; set; } = new();
    [JsonPropertyName("totals")]          public FranchiseBranchTotals Totals { get; set; } = new();
    [JsonPropertyName("outstandingBills")] public List<FranchiseOutstandingBill> OutstandingBills { get; set; } = new();
    [JsonPropertyName("payments")]        public List<FranchiseBranchPayment> Payments { get; set; } = new();
}
