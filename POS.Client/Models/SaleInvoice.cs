using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class SaleInvoice
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StoreId { get; set; } = string.Empty;

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; } = DateTime.Now;
    public string BillType { get; set; } = "invoice";

    [JsonPropertyName("status")]
    public string Status { get; set; } = "confirmed";   // draft | confirmed | cancelled
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? DueDate { get; set; }
    public bool IsWholesale { get; set; }
    public bool IsCredit { get; set; }
    public bool IsOnline { get; set; }

    /// <summary>Customer name for lists; blank for walk-in bills so only real names show.</summary>
    [JsonIgnore]
    public string CustomerNameDisplay =>
        string.IsNullOrWhiteSpace(CustomerEnglishName)
        || CustomerEnglishName.Trim().Equals("Walk-in", StringComparison.OrdinalIgnoreCase)
        || CustomerEnglishName.Trim().Equals("Walk-in Customer", StringComparison.OrdinalIgnoreCase)
            ? string.Empty : CustomerEnglishName.Trim();

    /// <summary>Customer cell of report grids: the name and mobile on one line (either may be missing; walk-in shows only the mobile).</summary>
    [JsonIgnore]
    public string CustomerLabel => string.Join("  ·  ",
        new[] { CustomerNameDisplay, CustomerMobile?.Trim() ?? string.Empty }.Where(part => !string.IsNullOrWhiteSpace(part)));

    // Customer info — server nests under "customer": { name, mobile, address, gstin }.
    // Write-only JSON setter fills the flat display props below; props stay settable
    // so WPF (Run.Text binds TwoWay by default) does not throw on a read-only target.
    [JsonPropertyName("customer")]
    public SaleCustomerNested? CustomerObj
    {
        set
        {
            if (value == null) return;
            CustomerEnglishName = value.Name;
            CustomerAddress     = value.Address;
            CustomerMobile      = value.Mobile;
            CustomerGstin       = value.Gstin;
        }
    }

    public string CustomerEnglishName { get; set; } = string.Empty;
    public string CustomerMarathiName { get; set; } = string.Empty;
    public string CustomerAddress { get; set; } = string.Empty;
    public string CustomerMobile { get; set; } = string.Empty;
    public string CustomerAadhar { get; set; } = string.Empty;
    public string CustomerGstin { get; set; } = string.Empty;

    // References
    public string RefBillPerson { get; set; } = string.Empty;
    public string RefBillNo { get; set; } = string.Empty;
    public string Narration { get; set; } = string.Empty;

    // Totals
    public decimal TotalQty { get; set; }
    public decimal TotalMrp { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Cess { get; set; }
    public decimal LineDiscountPercent { get; set; }
    public decimal LineDiscountAmount { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff { get; set; }
    public decimal GrandTotal { get; set; }

    // Server nests money totals under "summary"; fill flat GrandTotal for display.
    [JsonPropertyName("summary")]
    public SaleSummaryNested? SummaryObj
    {
        set
        {
            if (value == null) return;
            GrandTotal = value.GrandTotal > 0 ? value.GrandTotal : value.FinalAmount;
            TaxableAmount = value.TaxableAmount;
            RoundOff      = value.RoundOff;
            Cgst          = value.CgstAmount;
            Sgst          = value.SgstAmount;
            Cess          = value.CessAmount;
            LineDiscountAmount = value.TotalDiscountAmount;
        }
    }

    // Store name for the reports grid — populated client-side from the store list
    // by matching StoreId (the list endpoint returns storeId populated to its _id).
    [JsonIgnore]
    public string StoreDisplayName { get; set; } = string.Empty;

    // Combined GST shown as a single report column.
    [JsonIgnore]
    public decimal GstAmount => Cgst + Sgst;

    // Payment
    public string PaymentMethod { get; set; } = "cash";
    public decimal ReceivedAmount { get; set; }
    public decimal ReturnAmount { get; set; }

    /// <summary>Tender legs the bill was settled with (cash / upi / credit). Empty on legacy single-tender bills.</summary>
    [JsonPropertyName("paymentSplits")]
    public List<SalePaymentSplit> PaymentSplits { get; set; } = new();

    /// <summary>
    /// Sales-list "Payment" text. A single-tender, fully paid bill reads "cash"; a hybrid bill shows how
    /// the money came in — "Cash 200.00 · UPI 150.00 · Credit 100.00".
    /// </summary>
    [JsonIgnore]
    public string PaymentDisplay
    {
        get
        {
            var legs = PaymentSplits
                .Where(p => p.Amount > 0.004m && !string.Equals(p.Status, "failed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => (p.Method ?? string.Empty).Trim().ToLowerInvariant())
                .Select(g => (Method: g.Key, Amount: g.Sum(p => p.Amount)))
                .ToList();

            // Credit still owed with no explicit credit leg (older hybrid bills) is shown as the Credit part.
            var creditShown = legs.Where(l => l.Method == "credit").Sum(l => l.Amount);
            var uncovered = IsPaymentPending ? AmountDue - creditShown : 0m;
            if (uncovered > 0.01m && legs.Count > 0)
                legs.Add(("credit", uncovered));

            if (legs.Count <= 1) return PaymentMethod;
            return string.Join(" · ", legs.Select(l => $"{TenderName(l.Method)} {l.Amount:N2}"));
        }
    }

    private static string TenderName(string method) => method switch
    {
        "cash" => "Cash",
        "upi" => "UPI",
        "credit" => "Credit",
        "" => "Other",
        _ => char.ToUpperInvariant(method[0]) + method[1..],
    };

    [JsonPropertyName("paymentStatus")]
    public string PaymentStatus { get; set; } = "unpaid";   // unpaid | partial | paid

    [JsonPropertyName("paidAmount")]
    public decimal PaidAmount { get; set; }

    /// <summary>Unpaid exchange differences a sale return left on this bill (owed on account).</summary>
    [JsonPropertyName("exchangeDueAmount")]
    public decimal ExchangeDueAmount { get; set; }

    /// <summary>Outstanding receivable on this bill incl. unpaid exchange differences (never negative).</summary>
    [JsonIgnore]
    public decimal AmountDue => Math.Max(0, decimal.Round(GrandTotal + ExchangeDueAmount - PaidAmount, 2));

    /// <summary>
    /// Outstanding shown in report grids: <see cref="AmountDue"/> for a counted bill, zero for a cancelled or held
    /// (draft) one — nothing is owed on a bill that carries no revenue.
    /// </summary>
    [JsonIgnore]
    public decimal BillDue => CountsTowardTotals ? AmountDue : 0m;

    /// <summary>True when <see cref="BillDue"/> is positive (red "Due" cell).</summary>
    [JsonIgnore]
    public bool HasDue => BillDue > 0m;

    /// <summary>
    /// True when a confirmed invoice still owes money — drives the red highlight
    /// and the "Pending (Due)" filter in the sales list.
    /// </summary>
    [JsonIgnore]
    public bool IsPaymentPending =>
        AmountDue > 0.01m
        && string.Equals(BillType, "invoice", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Status, "confirmed", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// False for cancelled and draft (held) bills: they carry no revenue, so list/export money totals
    /// must leave them out (NF-D4).
    /// </summary>
    [JsonIgnore]
    public bool CountsTowardTotals => !string.Equals(Status, "cancelled", StringComparison.OrdinalIgnoreCase)
                                      && !string.Equals(Status, "draft", StringComparison.OrdinalIgnoreCase);

    /// <summary>Amount for totals: the value for a counted bill, null (blank cell, ignored by the total) otherwise.</summary>
    public static decimal? CountedAmount(SaleInvoice row, decimal value) => row.CountsTowardTotals ? value : null;

    public List<SaleInvoiceItem> Items { get; set; } = new();

    // Compact single-line label for the Today's-Sales panel, e.g.
    //   (SALE)Bill No: 3 DT:. 14/04/26 02:27 PM Rs.280
    //   ([E] SALE)Bill No: 1 ani DT:. 14/04/26 02:27 PM Rs.2000
    [JsonIgnore]
    public string DisplayLine
    {
        get
        {
            string type = string.Equals(BillType, "estimate", StringComparison.OrdinalIgnoreCase)
                ? "[E] SALE" : "SALE";
            string name = CustomerEnglishName;
            bool hasName = !string.IsNullOrWhiteSpace(name)
                           && !name.Equals("Walk-in", StringComparison.OrdinalIgnoreCase)
                           && !name.Equals("Walk-in Customer", StringComparison.OrdinalIgnoreCase);
            string mobilePart = string.IsNullOrWhiteSpace(CustomerMobile) ? string.Empty : $" {CustomerMobile.Trim()}";
            string namePart = (hasName ? $" {name}" : string.Empty) + mobilePart;
            return $"({type})Bill No: {BillNo}{namePart} DT:. {BillDate:dd/MM/yy hh:mm tt} Rs.{GrandTotal:0.##}";
        }
    }
}

// Nested shapes returned by the backend on GET /sales (read-only display).
public class SaleCustomerNested
{
    [JsonPropertyName("name")]    public string Name    { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string Mobile  { get; set; } = string.Empty;
    [JsonPropertyName("address")] public string Address { get; set; } = string.Empty;
    [JsonPropertyName("gstin")]   public string Gstin   { get; set; } = string.Empty;
}

public class SaleSummaryNested
{
    [JsonPropertyName("grandTotal")]            public decimal GrandTotal            { get; set; }
    [JsonPropertyName("finalAmount")]           public decimal FinalAmount           { get; set; }
    [JsonPropertyName("taxableAmount")]         public decimal TaxableAmount         { get; set; }
    [JsonPropertyName("roundOff")]              public decimal RoundOff              { get; set; }
    [JsonPropertyName("cgstAmount")]            public decimal CgstAmount            { get; set; }
    [JsonPropertyName("sgstAmount")]            public decimal SgstAmount            { get; set; }
    [JsonPropertyName("cessAmount")]            public decimal CessAmount            { get; set; }
    [JsonPropertyName("totalDiscountAmount")]   public decimal TotalDiscountAmount   { get; set; }
    [JsonPropertyName("overallDiscountPercent")]public decimal OverallDiscountPercent{ get; set; }
    [JsonPropertyName("overallDiscountAmount")] public decimal OverallDiscountAmount { get; set; }
}

// Shape sent to POST /sales
public class CreateSaleRequest
{
    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("customer")]
    public SaleCustomerPayload Customer { get; set; } = new();

    [JsonPropertyName("customerMarathiName")]
    public string CustomerMarathiName { get; set; } = string.Empty;

    [JsonPropertyName("customerAadhar")]
    public string CustomerAadhar { get; set; } = string.Empty;

    [JsonPropertyName("dueDate")]
    public string? DueDate { get; set; }

    [JsonPropertyName("isCredit")]
    public bool IsCredit { get; set; }

    [JsonPropertyName("refBillPerson")]
    public string RefBillPerson { get; set; } = string.Empty;

    [JsonPropertyName("refBillNo")]
    public string RefBillNo { get; set; } = string.Empty;

    [JsonPropertyName("narration")]
    public string Narration { get; set; } = string.Empty;

    [JsonPropertyName("freightCharges")]
    public decimal FreightCharges { get; set; }

    [JsonPropertyName("billDate")]
    public string BillDate { get; set; } = string.Empty;

    [JsonPropertyName("billType")]
    public string BillType { get; set; } = "invoice";

    // Null = not sent (Warehouse Selling: the server forces isWholesale/isOnline for /warehouse-sales).
    // Retail sends an explicit false — the server rejects wholesale store bills.
    [JsonPropertyName("isWholesale")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsWholesale { get; set; }

    [JsonPropertyName("isOnline")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsOnline { get; set; }

    // Optional salesman attribution for incentive. Id sent only when resolved
    // (dropped when null); code always sent so the server can re-resolve
    // authoritatively and an empty string clears attribution on edit.
    [JsonPropertyName("salesmanId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SalesmanId { get; set; }

    [JsonPropertyName("salesmanCode")]
    public string SalesmanCode { get; set; } = string.Empty;

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "cash";

    [JsonPropertyName("paidAmount")]
    public decimal PaidAmount { get; set; }

    // Hybrid-payment legs (cash/upi). Server records each leg; primary method
    // = first leg. Empty = single-tender (falls back to PaymentMethod/PaidAmount).
    [JsonPropertyName("paymentSplits")]
    public List<SalePaymentSplit> PaymentSplits { get; set; } = new();

    [JsonPropertyName("returnAmount")]
    public decimal ReturnAmount { get; set; }

    [JsonPropertyName("totalMrp")]
    public decimal TotalMrp { get; set; }

    [JsonPropertyName("items")]
    public List<SaleItemPayload> Items { get; set; } = new();

    [JsonPropertyName("summary")]
    public SaleSummaryPayload Summary { get; set; } = new();

    [JsonPropertyName("status")]
    public string Status { get; set; } = "confirmed";   // "draft" = held bill
}

// One settled payment leg. method must match server enum: cash | credit | upi.
public class SalePaymentSplit
{
    [JsonPropertyName("method")]
    public string Method { get; set; } = "cash";

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <summary>Server leg state: pending | completed | failed. Empty on write.</summary>
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Cash &amp; Bank account this leg settles into. Omitted from the payload
    /// when null — the server then auto-routes (cash → store drawer).
    /// </summary>
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    /// <summary>When this money came in (server-set; null on legs saved before payment tracking).</summary>
    [JsonPropertyName("paidAt")]
    [JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? PaidAt { get; set; }

    /// <summary>"bill" = tendered at billing; "settlement" = a later receipt against the due. Server-set.</summary>
    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Kind { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string Note { get; set; } = string.Empty;

    // ── Display helpers (payment history grid) ──
    [JsonIgnore] public string WhenLabel => PaidAt.HasValue ? POS.Client.Helpers.IstDateTime.Format(PaidAt.Value) : "—";
    [JsonIgnore] public string KindLabel => Kind == "settlement" ? "Later receipt" : "At billing";
    [JsonIgnore] public string MethodLabel => Method switch
    {
        "cash" => "Cash",
        "upi" => "UPI / Bank",
        "bank" => "Bank",
        "credit" => "Credit (unpaid)",
        _ => Method,
    };
    [JsonIgnore] public string StatusLabel => string.IsNullOrEmpty(Status) ? "Completed"
        : char.ToUpperInvariant(Status[0]) + Status[1..];
}

public class SaleCustomerPayload
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("mobile")]
    public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("gstin")]
    public string Gstin { get; set; } = string.Empty;
}

public class SaleItemPayload
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("batchId")]
    public string? BatchId { get; set; }  // null = server-side FIFO

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("freeQty")]
    public decimal FreeQty { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("cessPercent")]
    public decimal CessPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("discountAmount")]
    public decimal DiscountAmount { get; set; }

    [JsonPropertyName("taxableAmount")]
    public decimal TaxableAmount { get; set; }

    [JsonPropertyName("gstAmount")]
    public decimal GstAmount { get; set; }

    [JsonPropertyName("cessAmount")]
    public decimal CessAmount { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }
}

public class SaleSummaryPayload
{
    [JsonPropertyName("subtotal")]
    public decimal Subtotal { get; set; }

    [JsonPropertyName("taxableAmount")]
    public decimal TaxableAmount { get; set; }

    [JsonPropertyName("gstAmount")]
    public decimal GstAmount { get; set; }

    [JsonPropertyName("cgstAmount")]
    public decimal CgstAmount { get; set; }

    [JsonPropertyName("sgstAmount")]
    public decimal SgstAmount { get; set; }

    [JsonPropertyName("cessAmount")]
    public decimal CessAmount { get; set; }

    [JsonPropertyName("discountAmount")]
    public decimal DiscountAmount { get; set; }

    [JsonPropertyName("overallDiscountPercent")]
    public decimal OverallDiscountPercent { get; set; }

    [JsonPropertyName("overallDiscountAmount")]
    public decimal OverallDiscountAmount { get; set; }

    [JsonPropertyName("totalDiscountAmount")]
    public decimal TotalDiscountAmount { get; set; }

    [JsonPropertyName("roundOff")]
    public decimal RoundOff { get; set; }

    [JsonPropertyName("finalAmount")]
    public decimal FinalAmount { get; set; }

    [JsonPropertyName("grandTotal")]
    public decimal GrandTotal { get; set; }
}
