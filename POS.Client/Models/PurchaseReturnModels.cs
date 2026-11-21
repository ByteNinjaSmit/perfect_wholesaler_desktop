using System.Text.Json.Serialization;

namespace POS.Client.Models;

// ═══════════════════════════════════════════════════════════════════════════
//  Purchase Return — desktop DTOs.
//  Mirrors backend src/modules/returns (return.validation.ts / return.model.ts).
//  • Eligible + from-purchase reads  → PurchaseForReturn
//  • Create payload                  → CreatePurchaseReturnRequest
//  • Metadata edit payload           → UpdatePurchaseReturnRequest
//  • Right-panel list rows           → PurchaseReturnListItem
//  • View / reprint detail           → PurchaseReturnDetail
// ═══════════════════════════════════════════════════════════════════════════

// ── Shared: populated supplier ──────────────────────────────────────────────
public class ReturnSupplierInfo
{
    [JsonPropertyName("_id")]    public string Id     { get; set; } = string.Empty;
    [JsonPropertyName("name")]   public string Name   { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("gstin")]  public string Gstin  { get; set; } = string.Empty;
}

// ── Shared: populated product ───────────────────────────────────────────────
public class ReturnProductInfo
{
    [JsonPropertyName("_id")]     public string Id      { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name    { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("unit")]    public string Unit    { get; set; } = string.Empty;
}

// ── Shared: populated original purchase reference ───────────────────────────
public class OriginalPurchaseRef
{
    [JsonPropertyName("_id")]             public string Id              { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]        public DateTime BillDate      { get; set; }
    [JsonPropertyName("billType")]        public string BillType        { get; set; } = string.Empty;
}

// ── Summary block (return.model.ts ISummary subset) ─────────────────────────
public class ReturnSummary
{
    [JsonPropertyName("subtotal")]              public decimal Subtotal              { get; set; }
    [JsonPropertyName("taxableAmount")]         public decimal TaxableAmount         { get; set; }
    [JsonPropertyName("gstAmount")]             public decimal GstAmount             { get; set; }
    [JsonPropertyName("discountAmount")]        public decimal DiscountAmount        { get; set; }
    [JsonPropertyName("overallDiscountPercent")] public decimal OverallDiscountPercent { get; set; }
    [JsonPropertyName("overallDiscountAmount")] public decimal OverallDiscountAmount { get; set; }
    [JsonPropertyName("roundOff")]              public decimal RoundOff              { get; set; }
    [JsonPropertyName("finalAmount")]           public decimal FinalAmount           { get; set; }
}

// ── Settlement block ────────────────────────────────────────────────────────
public class ReturnSettlement
{
    [JsonPropertyName("type")]      public string Type      { get; set; } = "debit_note";
    [JsonPropertyName("amount")]    public decimal Amount   { get; set; }
    [JsonPropertyName("refundMode")] public string RefundMode { get; set; } = string.Empty;
    [JsonPropertyName("reference")] public string Reference { get; set; } = string.Empty;
    [JsonPropertyName("notes")]     public string Notes     { get; set; } = string.Empty;
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — original purchase available for return
//  (returns/purchases/eligible  +  returns/purchases/from-purchase/:id)
// ════════════════════════════════════════════════════════════════════════════
public class PurchaseForReturn
{
    [JsonPropertyName("_id")]             public string Id              { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]        public DateTime BillDate      { get; set; }
    [JsonPropertyName("billType")]        public string BillType        { get; set; } = string.Empty;
    [JsonPropertyName("paymentMethod")]   public string PaymentMethod   { get; set; } = string.Empty;
    [JsonPropertyName("status")]          public string Status          { get; set; } = string.Empty;
    [JsonPropertyName("gstStateType")]    public string GstStateType    { get; set; } = "Within State";
    [JsonPropertyName("totalQty")]        public decimal TotalQty       { get; set; }

    // Denormalised supplier fields are always present on the purchase doc.
    [JsonPropertyName("supplierName")]    public string SupplierName    { get; set; } = string.Empty;
    [JsonPropertyName("supplierMobile")]  public string SupplierMobile  { get; set; } = string.Empty;
    [JsonPropertyName("supplierGstin")]   public string SupplierGstin   { get; set; } = string.Empty;
    [JsonPropertyName("supplierAddress")] public string SupplierAddress { get; set; } = string.Empty;

    [JsonPropertyName("summary")]         public ReturnSummary Summary  { get; set; } = new();
    [JsonPropertyName("items")]           public List<PurchaseForReturnItem> Items { get; set; } = new();

    // Eligible-list display helper.
    [JsonIgnore]
    public string DisplayLine =>
        $"Bill: {ReferenceNumber}" +
        (string.IsNullOrWhiteSpace(SupplierName) ? string.Empty : $"  ·  {SupplierName}") +
        $"  ·  {BillDate:dd/MM/yy}  ·  Rs.{Summary.FinalAmount:0.##}";
}

public class PurchaseForReturnItem
{
    [JsonPropertyName("_id")]            public string Id { get; set; } = string.Empty;
    [JsonPropertyName("productId")]      public ReturnProductInfo? Product { get; set; }
    [JsonPropertyName("qty")]            public decimal Qty             { get; set; }
    [JsonPropertyName("freeQty")]        public decimal FreeQty         { get; set; }
    [JsonPropertyName("mrp")]            public decimal Mrp             { get; set; }
    [JsonPropertyName("rateWithoutGST")] public decimal RateWithoutGST  { get; set; }
    [JsonPropertyName("rateWithGST")]    public decimal RateWithGST     { get; set; }
    [JsonPropertyName("gstPercent")]     public decimal GstPercent      { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("taxableAmount")]  public decimal TaxableAmount   { get; set; }
    [JsonPropertyName("totalAmount")]    public decimal TotalAmount     { get; set; }
    [JsonPropertyName("returnedQty")]    public decimal ReturnedQty     { get; set; }
    [JsonPropertyName("remainingQty")]   public decimal RemainingQty    { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  WRITE — create payload (createPurchaseReturnSchema)
// ════════════════════════════════════════════════════════════════════════════
public class CreatePurchaseReturnRequest
{
    [JsonPropertyName("originalPurchaseId")] public string OriginalPurchaseId { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")]    public string? ReferenceNumber   { get; set; }
    [JsonPropertyName("returnDate")]         public string? ReturnDate        { get; set; }
    [JsonPropertyName("returnType")]         public string ReturnType         { get; set; } = "invoice";
    [JsonPropertyName("returnCategory")]     public string? ReturnCategory    { get; set; }
    [JsonPropertyName("items")]              public List<PurchaseReturnItemRequest> Items { get; set; } = new();
    [JsonPropertyName("reason")]             public string? Reason            { get; set; }
    [JsonPropertyName("notes")]              public string? Notes             { get; set; }
    [JsonPropertyName("reasonCode")]         public string? ReasonCode        { get; set; }
    [JsonPropertyName("settlement")]         public PurchaseReturnSettlementRequest Settlement { get; set; } = new();
    [JsonPropertyName("status")]             public string Status             { get; set; } = "completed";
}

public class PurchaseReturnItemRequest
{
    [JsonPropertyName("productId")]      public string ProductId   { get; set; } = string.Empty;
    [JsonPropertyName("qty")]            public decimal Qty        { get; set; }
    [JsonPropertyName("reasonCode")]     public string? ReasonCode { get; set; }
    [JsonPropertyName("itemNotes")]      public string? ItemNotes  { get; set; }
    [JsonPropertyName("replacementQty")] public decimal ReplacementQty { get; set; }
}

public class PurchaseReturnSettlementRequest
{
    [JsonPropertyName("type")]      public string Type      { get; set; } = "debit_note";
    [JsonPropertyName("amount")]    public decimal Amount   { get; set; }
    [JsonPropertyName("refundMode")] public string? RefundMode { get; set; }
    [JsonPropertyName("reference")] public string? Reference { get; set; }
    [JsonPropertyName("notes")]     public string? Notes     { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  WRITE — metadata edit payload (updatePurchaseReturnSchema)
// ════════════════════════════════════════════════════════════════════════════
public class UpdatePurchaseReturnRequest
{
    [JsonPropertyName("referenceNumber")] public string? ReferenceNumber { get; set; }
    [JsonPropertyName("returnDate")]      public string? ReturnDate      { get; set; }
    [JsonPropertyName("returnType")]      public string? ReturnType      { get; set; }
    [JsonPropertyName("returnCategory")]  public string? ReturnCategory  { get; set; }
    [JsonPropertyName("reason")]          public string? Reason          { get; set; }
    [JsonPropertyName("notes")]           public string? Notes           { get; set; }
    [JsonPropertyName("reasonCode")]      public string? ReasonCode      { get; set; }
    [JsonPropertyName("settlement")]      public PurchaseReturnSettlementRequest? Settlement { get; set; }
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — right-panel list row (returns/purchases)
// ════════════════════════════════════════════════════════════════════════════
public class PurchaseReturnListItem
{
    [JsonPropertyName("_id")]            public string Id             { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("returnDate")]    public DateTime ReturnDate    { get; set; }
    [JsonPropertyName("returnCategory")] public string ReturnCategory { get; set; } = string.Empty;
    [JsonPropertyName("status")]        public string Status         { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]      public decimal TotalQty      { get; set; }
    [JsonPropertyName("summary")]       public ReturnSummary Summary { get; set; } = new();
    [JsonPropertyName("settlement")]    public ReturnSettlement Settlement { get; set; } = new();
    [JsonPropertyName("supplierId")]    public ReturnSupplierInfo? Supplier { get; set; }
    [JsonPropertyName("originalPurchaseId")] public OriginalPurchaseRef? OriginalPurchase { get; set; }

    [JsonIgnore] public decimal GrandTotal => Summary.FinalAmount;
    [JsonIgnore] public string SupplierName => Supplier?.Name ?? string.Empty;

    [JsonIgnore]
    public string DisplayLine
    {
        get
        {
            string namePart = !string.IsNullOrWhiteSpace(SupplierName) ? $" {SupplierName}" : string.Empty;
            return $"(RTN){ReferenceNumber}{namePart} DT:. {ReturnDate:dd/MM/yy} Rs.{GrandTotal:0.##}";
        }
    }
}

// ════════════════════════════════════════════════════════════════════════════
//  READ — full return detail (returns/purchases/:id) — view / edit / reprint
// ════════════════════════════════════════════════════════════════════════════
public class PurchaseReturnDetail
{
    [JsonPropertyName("_id")]            public string Id             { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("returnDate")]    public DateTime ReturnDate    { get; set; }
    [JsonPropertyName("returnType")]    public string ReturnType     { get; set; } = "invoice";
    [JsonPropertyName("returnCategory")] public string ReturnCategory { get; set; } = string.Empty;
    [JsonPropertyName("reason")]        public string Reason         { get; set; } = string.Empty;
    [JsonPropertyName("notes")]         public string Notes          { get; set; } = string.Empty;
    [JsonPropertyName("reasonCode")]    public string ReasonCode     { get; set; } = string.Empty;
    [JsonPropertyName("status")]        public string Status         { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]      public decimal TotalQty      { get; set; }
    [JsonPropertyName("summary")]       public ReturnSummary Summary { get; set; } = new();
    [JsonPropertyName("settlement")]    public ReturnSettlement Settlement { get; set; } = new();
    [JsonPropertyName("supplierId")]    public ReturnSupplierInfo? Supplier { get; set; }
    [JsonPropertyName("originalPurchaseId")] public OriginalPurchaseRef? OriginalPurchase { get; set; }
    [JsonPropertyName("items")]         public List<PurchaseReturnDetailItem> Items { get; set; } = new();
}

public class PurchaseReturnDetailItem
{
    [JsonPropertyName("productId")]      public ReturnProductInfo? Product { get; set; }
    [JsonPropertyName("qty")]            public decimal Qty             { get; set; }
    [JsonPropertyName("mrp")]            public decimal Mrp             { get; set; }
    [JsonPropertyName("rateWithoutGST")] public decimal RateWithoutGST  { get; set; }
    [JsonPropertyName("rateWithGST")]    public decimal RateWithGST     { get; set; }
    [JsonPropertyName("gstPercent")]     public decimal GstPercent      { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("taxableAmount")]  public decimal TaxableAmount   { get; set; }
    [JsonPropertyName("gstAmount")]      public decimal GstAmount       { get; set; }
    [JsonPropertyName("totalAmount")]    public decimal TotalAmount     { get; set; }
    [JsonPropertyName("reasonCode")]     public string ReasonCode       { get; set; } = string.Empty;
    [JsonPropertyName("itemNotes")]      public string ItemNotes        { get; set; } = string.Empty;
    [JsonPropertyName("replacementQty")] public decimal ReplacementQty  { get; set; }
}
