using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ════════════════════════════════════════════════════════════════════════
// Purchase Report ▸ Supplier Accounts — GET /ledger/suppliers/accounts and
// GET /ledger/suppliers/:id/payments. The server speaks "purchases / paid"; the
// shared accounts panel speaks "sales / received", so the DTOs below are mapped
// onto AccountGroupRow / FranchiseBranchPayment (one panel, no duplicate UI).
// ════════════════════════════════════════════════════════════════════════

/// <summary>One supplier row of the accounts report.</summary>
public class SupplierAccountDto
{
    [JsonPropertyName("supplierId")] [JsonConverter(typeof(FlexibleStringConverter))] public string SupplierId { get; set; } = string.Empty;
    [JsonPropertyName("supplierName")] public string SupplierName { get; set; } = string.Empty;
    [JsonPropertyName("bills")]        public int     Bills        { get; set; }
    [JsonPropertyName("purchases")]    public decimal Purchases    { get; set; }
    [JsonPropertyName("paid")]         public decimal Paid         { get; set; }
    [JsonPropertyName("outstanding")]  public decimal Outstanding  { get; set; }
    [JsonPropertyName("ledgerPayable")] public decimal LedgerPayable { get; set; }

    [JsonPropertyName("lastBillDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastBillDate { get; set; }

    [JsonPropertyName("lastPaymentDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastPaymentDate { get; set; }

    [JsonPropertyName("byAccount")] public List<FranchiseAccountReceipt> ByAccount { get; set; } = new();
}

public class SupplierAccountTotalsDto
{
    [JsonPropertyName("suppliers")]   public int     Suppliers   { get; set; }
    [JsonPropertyName("bills")]       public int     Bills       { get; set; }
    [JsonPropertyName("purchases")]   public decimal Purchases   { get; set; }
    [JsonPropertyName("paid")]        public decimal Paid        { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
    [JsonPropertyName("cashPaid")]    public decimal CashPaid    { get; set; }
    [JsonPropertyName("bankPaid")]    public decimal BankPaid    { get; set; }
    [JsonPropertyName("upiPaid")]     public decimal UpiPaid     { get; set; }
}

/// <summary>Response of GET /ledger/suppliers/accounts.</summary>
public class SupplierAccountsDto
{
    [JsonPropertyName("totals")]    public SupplierAccountTotalsDto Totals { get; set; } = new();
    [JsonPropertyName("suppliers")] public List<SupplierAccountDto> Suppliers { get; set; } = new();
}

/// <summary>A supplier as an accounts-panel row (Sales = purchases, Received = paid to the supplier).</summary>
public class SupplierAccountRow : AccountGroupRow
{
    public string SupplierId { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>All-time party-ledger payable (opening, returns and advances included): what "Pay" settles.</summary>
    public decimal LedgerPayable { get; set; }

    [JsonIgnore] public override string GroupKey => SupplierId;
    [JsonIgnore] public override string DisplayName => SupplierName;

    /// <summary>Pay is offered while anything is owed — on the filtered bills or on the supplier's ledger.</summary>
    [JsonIgnore] public override bool HasOutstanding => Outstanding > 0m || LedgerPayable > 0m;

    public static SupplierAccountRow From(SupplierAccountDto d)
    {
        var row = new SupplierAccountRow
        {
            SupplierId = d.SupplierId, SupplierName = d.SupplierName, LedgerPayable = d.LedgerPayable,
            Bills = d.Bills, Sales = d.Purchases, Received = d.Paid, Outstanding = d.Outstanding,
            LastBillDate = d.LastBillDate, LastPaymentDate = d.LastPaymentDate, ByAccount = d.ByAccount,
        };
        row.ApplyShares();
        return row;
    }
}

public static class SupplierAccountMapper
{
    public static FranchiseAccountTotals ToTotals(SupplierAccountTotalsDto t) => new()
    {
        Bills = t.Bills, Sales = t.Purchases, Received = t.Paid, Outstanding = t.Outstanding,
        CashReceived = t.CashPaid, BankReceived = t.BankPaid, UpiReceived = t.UpiPaid,
    };
}

/// <summary>One payment made to a supplier (at billing, FIFO settlement or advance).</summary>
public class SupplierPaymentDto : FranchisePaymentLeg
{
    [JsonPropertyName("billId")] [JsonConverter(typeof(FlexibleStringConverter))] public string BillId { get; set; } = string.Empty;
    [JsonPropertyName("billNo")] [JsonConverter(typeof(FlexibleStringConverter))] public string BillNo { get; set; } = string.Empty;
    [JsonPropertyName("paidBy")] public string PaidBy { get; set; } = string.Empty;
}

/// <summary>Response of GET /ledger/suppliers/:id/payments.</summary>
public class SupplierPaymentsDto
{
    [JsonPropertyName("count")]    public int     Count { get; set; }
    [JsonPropertyName("total")]    public decimal Total { get; set; }
    [JsonPropertyName("payments")] public List<SupplierPaymentDto> Payments { get; set; } = new();

    /// <summary>Maps onto the shared payments list (Received By = paid by; settlements have no bill so Bill No is "—").</summary>
    public IReadOnlyList<FranchiseBranchPayment> ToPayments() => Payments.Select(p => new FranchiseBranchPayment
    {
        Date = p.Date, Method = p.Method, AccountId = p.AccountId, AccountName = p.AccountName, AccountType = p.AccountType,
        Amount = p.Amount, Kind = p.Kind, Note = p.Note, ReceivedBy = p.PaidBy,
        BillId = p.BillId, BillNo = string.IsNullOrEmpty(p.BillNo) ? "—" : p.BillNo,
    }).ToList();
}
