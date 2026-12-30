using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class SaleForReturn
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    // Server emits billNo as a number → accept number or string.
    [JsonPropertyName("billNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; }

    [JsonPropertyName("customer")]
    public SaleCustomerNested? Customer { get; set; }

    /// <summary>Sale's store (server populates { _id, name } → id). Empty for warehouse sales.</summary>
    [JsonPropertyName("storeId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("isWholesale")]
    public bool IsWholesale { get; set; }

    [JsonPropertyName("isOnline")]
    public bool IsOnline { get; set; }

    public decimal GrandTotal { get; set; }

    [JsonPropertyName("summary")]
    public SaleSummaryNested? SummaryObj
    {
        set
        {
            if (value == null) return;
            GrandTotal = value.GrandTotal > 0 ? value.GrandTotal : value.FinalAmount;
        }
    }

    [JsonPropertyName("items")]
    public List<SaleForReturnItem> Items { get; set; } = new();
}

public class SaleForReturnItem
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("productId")]
    public SaleReturnProductInfo? ProductInfo { get; set; }

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("returnedQty")]
    public decimal ReturnedQty { get; set; }

    [JsonPropertyName("remainingQty")]
    public decimal RemainingQty { get; set; }
}

public class SaleReturnProductInfo
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;
}

// POST /returns/sales — full payload (createSaleReturnSchema).
// Null optional props are dropped at serialization (Zod rejects null).
public class CreateSaleReturnRequest
{
    [JsonPropertyName("originalSaleId")]
    public string OriginalSaleId { get; set; } = string.Empty;

    [JsonPropertyName("returnMode")]
    public string ReturnMode { get; set; } = "refund";   // refund | exchange | exchange_with_diff

    [JsonPropertyName("returnType")]
    public string ReturnType { get; set; } = "invoice";  // invoice | estimate

    [JsonPropertyName("items")]
    public List<SaleReturnItemRequest> Items { get; set; } = new();

    [JsonPropertyName("exchangeItems")]
    public List<SaleReturnExchangeItemRequest>? ExchangeItems { get; set; }

    [JsonPropertyName("settlement")]
    public SaleReturnSettlementRequest Settlement { get; set; } = new();

    // Location scope — super admin sends one; store users leave null (server locks to their store).
    [JsonPropertyName("scopeStoreId")]
    public string? ScopeStoreId { get; set; }

    [JsonPropertyName("scopeWarehouseId")]
    public string? ScopeWarehouseId { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("reasonCode")]
    public string? ReasonCode { get; set; }   // damaged|size_issue|manufacturing_defect|wrong_product|other

    [JsonPropertyName("damageDisposition")]
    public string? DamageDisposition { get; set; }   // restock|damage_stock|supplier_return

    [JsonPropertyName("referenceNumber")]
    public string? ReferenceNumber { get; set; }

    [JsonPropertyName("returnDate")]
    public string? ReturnDate { get; set; }

    [JsonPropertyName("overallDiscountPercent")]
    public decimal OverallDiscountPercent { get; set; }

    [JsonPropertyName("overallDiscountAmount")]
    public decimal OverallDiscountAmount { get; set; }

    [JsonPropertyName("exchangeOverallDiscountPercent")]
    public decimal ExchangeOverallDiscountPercent { get; set; }

    [JsonPropertyName("exchangeOverallDiscountAmount")]
    public decimal ExchangeOverallDiscountAmount { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = "completed";
}

public class SaleReturnItemRequest
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }
}

// Exchange item — fully specified (selling rate/gst/disc may differ from master).
public class SaleReturnExchangeItemRequest
{
    [JsonPropertyName("productId")]      public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")]            public decimal Qty { get; set; }
    [JsonPropertyName("rate")]           public decimal Rate { get; set; }
    [JsonPropertyName("retailRate")]     public decimal RetailRate { get; set; }
    [JsonPropertyName("gstPercent")]     public decimal GstPercent { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
}

public class SaleReturnSettlementRequest
{
    [JsonPropertyName("type")]       public string Type      { get; set; } = "cash";
    [JsonPropertyName("direction")]  public string Direction { get; set; } = "refund_to_customer";
    [JsonPropertyName("amount")]     public decimal Amount   { get; set; }
    [JsonPropertyName("refundMode")] public string? RefundMode { get; set; }
    // Explicit Cash & Bank account to route the cash/bank movement to. Null → server auto-resolves by method.
    [JsonPropertyName("accountId")]  public string? AccountId { get; set; }
    // collect_from_customer only — per-tender split (cash + UPI) from Payment & Save.
    [JsonPropertyName("collectSplits")] public List<CollectSplitRequest>? CollectSplits { get; set; }
    // collect_from_customer only — part of the exchange difference left unpaid on the customer's
    // account (udhaar). Needs CustomerName + CustomerMobile. Null when collected in full.
    [JsonPropertyName("dueAmount")]  public decimal? DueAmount { get; set; }
    [JsonPropertyName("notes")]      public string? Notes    { get; set; }
    // wallet (store credit) or unpaid exchange due — customer the credit / due is held for.
    [JsonPropertyName("customerName")]   public string? CustomerName   { get; set; }
    [JsonPropertyName("customerMobile")] public string? CustomerMobile { get; set; }
}

public class CollectSplitRequest
{
    [JsonPropertyName("method")]    public string Method    { get; set; } = "cash";  // cash | upi | card | bank
    [JsonPropertyName("accountId")] public string? AccountId { get; set; }
    [JsonPropertyName("amount")]    public decimal Amount    { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — eligible sale (returns/sales/eligible) — dropdown only, no items
// ════════════════════════════════════════════════════════════════════════════
public class EligibleSale
{
    [JsonPropertyName("_id")]        public string Id        { get; set; } = string.Empty;
    [JsonPropertyName("billNo")]     public int BillNo       { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]   public DateTime BillDate { get; set; }
    [JsonPropertyName("billType")]   public string BillType  { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]   public decimal TotalQty { get; set; }
    [JsonPropertyName("isWholesale")] public bool IsWholesale { get; set; }
    [JsonPropertyName("isOnline")]   public bool IsOnline    { get; set; }
    [JsonPropertyName("customer")]   public SaleCustomerNested? Customer { get; set; }
    [JsonPropertyName("summary")]    public SaleSummaryNested? Summary { get; set; }

    [JsonIgnore] public decimal GrandTotal => Summary == null ? 0 : (Summary.GrandTotal > 0 ? Summary.GrandTotal : Summary.FinalAmount);
    [JsonIgnore] public string CustomerName => Customer?.Name ?? "Walk-in";
    [JsonIgnore] public string SaleType => IsOnline ? "Online" : (IsWholesale ? "Wholesale" : "Retail");
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — right-panel list row (returns/sales)
// ════════════════════════════════════════════════════════════════════════════
public class SaleReturnSettlementInfo
{
    [JsonPropertyName("type")]      public string Type      { get; set; } = string.Empty;
    [JsonPropertyName("direction")] public string Direction { get; set; } = string.Empty;
    [JsonPropertyName("amount")]    public decimal Amount   { get; set; }
    [JsonPropertyName("refundMode")] public string RefundMode { get; set; } = string.Empty;
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
    [JsonPropertyName("collectSplits")] public List<SaleReturnCollectSplitInfo> CollectSplits { get; set; } = new();
    /// <summary>collect_from_customer only — part of the exchange difference left unpaid (udhaar).</summary>
    [JsonPropertyName("dueAmount")] public decimal? DueAmount { get; set; }
    [JsonPropertyName("notes")]     public string Notes     { get; set; } = string.Empty;

    // ── Read-only viewer helpers ──
    [JsonIgnore] public decimal Due => DueAmount ?? 0m;
    [JsonIgnore] public bool HasDue => Due > 0.01m;
    [JsonIgnore] public bool IsCollect => Direction == "collect_from_customer";
    /// <summary>Collected now (Cash / UPI) = splits, else amount − unpaid due.</summary>
    [JsonIgnore] public decimal Collected => CollectSplits.Count > 0 ? CollectSplits.Sum(c => c.Amount) : Math.Max(0m, Amount - Due);
    [JsonIgnore] public bool ShowCollected => IsCollect && (Type == "cash" || Type == "bank");
    [JsonIgnore] public bool HasRail => !string.IsNullOrWhiteSpace(RailLine);
    /// <summary>"UPI · HDFC Current" / "Cash 250 + UPI 150" — how the money actually moved.</summary>
    [JsonIgnore]
    public string RailLine
    {
        get
        {
            if (CollectSplits.Count > 0)
                return string.Join(" + ", CollectSplits.Select(c =>
                    $"{c.Method.ToUpperInvariant()} {c.Amount:N2}{(c.Account?.HasValue == true ? $" ({c.Account.Name})" : string.Empty)}"));
            var rail = string.IsNullOrWhiteSpace(RefundMode) ? (Type is "cash" or "bank" ? Type : string.Empty) : RefundMode;
            if (string.IsNullOrWhiteSpace(rail)) return string.Empty;
            return Account?.HasValue == true ? $"{rail.ToUpperInvariant()}  ·  {Account.Name}" : rail.ToUpperInvariant();
        }
    }
}

public class SaleReturnCollectSplitInfo
{
    [JsonPropertyName("method")]    public string Method   { get; set; } = string.Empty;
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
    [JsonPropertyName("amount")]    public decimal Amount  { get; set; }
}

public class SaleReturnListItem
{
    [JsonPropertyName("_id")]            public string Id { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [JsonPropertyName("billNo")]        public int BillNo            { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("returnDate")]    public DateTime ReturnDate    { get; set; }
    [JsonPropertyName("returnMode")]    public string ReturnMode     { get; set; } = "refund";
    [JsonPropertyName("status")]        public string Status         { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]      public decimal TotalQty      { get; set; }
    [JsonPropertyName("priceDifference")] public decimal PriceDifference { get; set; }
    [JsonPropertyName("summary")]       public SaleSummaryNested Summary { get; set; } = new();
    [JsonPropertyName("settlement")]    public SaleReturnSettlementInfo Settlement { get; set; } = new();
    [JsonPropertyName("customer")]      public SaleCustomerNested? Customer { get; set; }
    [JsonPropertyName("originalSaleId")] public OriginalSaleRef? OriginalSale { get; set; }

    [JsonIgnore] public decimal GrandTotal => Summary.GrandTotal > 0 ? Summary.GrandTotal : Summary.FinalAmount;
    [JsonIgnore] public string CustomerName => Customer?.Name ?? "Walk-in";

    [JsonIgnore]
    public string DisplayLine
    {
        get
        {
            string namePart = !string.IsNullOrWhiteSpace(CustomerName) ? $" {CustomerName}" : string.Empty;
            return $"(SRN){ReferenceNumber}{namePart} DT:. {ReturnDate:dd/MM/yy} Rs.{GrandTotal:0.##}";
        }
    }
}

public class OriginalSaleRef
{
    [JsonPropertyName("_id")]             public string Id              { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [JsonPropertyName("billNo")]          public int BillNo             { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]        public DateTime BillDate      { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — full detail (returns/sales/:id) — read-only view modal
// ════════════════════════════════════════════════════════════════════════════
public class SaleReturnDetail
{
    [JsonPropertyName("_id")]            public string Id { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [JsonPropertyName("billNo")]        public int BillNo            { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("returnDate")]    public DateTime ReturnDate    { get; set; }
    [JsonPropertyName("returnType")]    public string ReturnType     { get; set; } = "invoice";
    [JsonPropertyName("returnMode")]    public string ReturnMode     { get; set; } = "refund";
    [JsonPropertyName("reason")]        public string Reason         { get; set; } = string.Empty;
    [JsonPropertyName("reasonCode")]    public string ReasonCode     { get; set; } = string.Empty;
    [JsonPropertyName("damageDisposition")] public string DamageDisposition { get; set; } = string.Empty;
    [JsonPropertyName("storeId")]       public PopulatedRef? Store   { get; set; }
    [JsonPropertyName("status")]        public string Status         { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]      public decimal TotalQty      { get; set; }
    [JsonPropertyName("exchangeTotalQty")] public decimal ExchangeTotalQty { get; set; }
    [JsonPropertyName("priceDifference")] public decimal PriceDifference { get; set; }
    [JsonPropertyName("summary")]       public SaleSummaryNested Summary { get; set; } = new();
    [JsonPropertyName("exchangeSummary")] public SaleSummaryNested ExchangeSummary { get; set; } = new();
    [JsonPropertyName("settlement")]    public SaleReturnSettlementInfo Settlement { get; set; } = new();
    [JsonPropertyName("customer")]      public SaleCustomerNested? Customer { get; set; }
    [JsonPropertyName("originalSaleId")] public OriginalSaleRef? OriginalSale { get; set; }
    [JsonPropertyName("items")]         public List<SaleReturnDetailItem> Items { get; set; } = new();
    [JsonPropertyName("exchangeItems")] public List<SaleReturnDetailItem> ExchangeItems { get; set; } = new();

    [JsonIgnore] public bool HasExchange => ExchangeItems.Count > 0;
}

public class SaleReturnDetailItem
{
    // productId stays a plain id; the server adds the name and barcode beside it (empty from an older server).
    [JsonPropertyName("productId")]      public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("productName")]    public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("barcode")]        public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("qty")]            public decimal Qty            { get; set; }
    /// <summary>Unit price the line's GST was worked out on.</summary>
    [JsonPropertyName("rateWithoutGST")] public decimal RateWithoutGst { get; set; }
    [JsonPropertyName("rateWithGST")]    public decimal RateWithGst    { get; set; }
    [JsonPropertyName("retailRate")]     public decimal RetailRate     { get; set; }
    [JsonPropertyName("mrp")]            public decimal Mrp            { get; set; }
    [JsonPropertyName("gstPercent")]     public decimal GstPercent     { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("taxableAmount")]  public decimal TaxableAmount  { get; set; }
    [JsonPropertyName("gstAmount")]      public decimal GstAmount      { get; set; }
    [JsonPropertyName("totalAmount")]    public decimal TotalAmount    { get; set; }

    /// <summary>The price shown against the item: with GST when known (as on the sale viewer).</summary>
    [JsonIgnore]
    public decimal UnitRate => RateWithGst > 0 ? RateWithGst : RetailRate > 0 ? RetailRate : RateWithoutGst;
}
