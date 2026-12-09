using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

// ── Party API response DTOs (server uses unified Party model, type=supplier) ──
file class PartyPagedResponse
{
    [JsonPropertyName("success")] public bool Success { get; set; }
    [JsonPropertyName("data")]    public List<PartyItemDto> Data { get; set; } = new();
}

file class PartyItemDto
{
    [JsonPropertyName("_id")]     public string Id      { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name    { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string Mobile  { get; set; } = string.Empty;
    [JsonPropertyName("gstin")]   public string Gstin   { get; set; } = string.Empty;
    [JsonPropertyName("address")] public PartyAddressDto Address { get; set; } = new();
    [JsonPropertyName("isActive")] public bool IsActive { get; set; } = true;
}

file class PartyAddressDto
{
    [JsonPropertyName("billing")] public PartyBillingDto Billing { get; set; } = new();
}

file class PartyBillingDto
{
    [JsonPropertyName("fullAddress")] public string FullAddress { get; set; } = string.Empty;
    [JsonPropertyName("state")]       public string State       { get; set; } = string.Empty;
}

// ── Purchase list API response (sendPaginated: { success, data:[], pagination }) ──
file class PurchaseListResponse
{
    [JsonPropertyName("success")]    public bool Success { get; set; }
    [JsonPropertyName("data")]       public List<PurchaseListItemDto> Data { get; set; } = new();
    [JsonPropertyName("pagination")] public PurchaseListPaginationDto? Pagination { get; set; }
}

file class PurchaseListPaginationDto
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("page")]  public int Page  { get; set; }
    [JsonPropertyName("limit")] public int Limit { get; set; }
}

/// <summary>Single place that turns a purchase's paymentMethod + paymentStatus into the bill-type label.</summary>
file static class PurchaseBillTypeLabel
{
    public static string From(string? paymentMethod, string? paymentStatus)
    {
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        if (string.Equals(paymentStatus, "partial", ci)) return "Part-paid";
        if (string.Equals(paymentStatus, "unpaid", ci) || string.Equals(paymentMethod, "credit", ci)) return "Credit";
        return paymentMethod?.ToLowerInvariant() is "upi" or "neft" or "imps" or "rtgs" or "card" ? "UPI" : "Cash";
    }
}

file class PurchaseListItemDto
{
    [JsonPropertyName("_id")]             public string Id              { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]        public DateTime BillDate      { get; set; }
    [JsonPropertyName("billType")]        public string BillType        { get; set; } = string.Empty;
    [JsonPropertyName("paymentMethod")]   public string PaymentMethod   { get; set; } = string.Empty;
    [JsonPropertyName("paymentStatus")]   public string? PaymentStatus  { get; set; }
    [JsonPropertyName("status")]          public string Status          { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")]        public decimal TotalQty       { get; set; }
    [JsonPropertyName("supplierName")]    public string SupplierName    { get; set; } = string.Empty;
    [JsonPropertyName("supplierAddress")] public string SupplierAddress { get; set; } = string.Empty;
    [JsonPropertyName("supplierMobile")]  public string SupplierMobile  { get; set; } = string.Empty;
    [JsonPropertyName("supplierGstin")]   public string SupplierGstin   { get; set; } = string.Empty;
    [JsonPropertyName("gstStateType")]    public string GstStateType    { get; set; } = string.Empty;
    [JsonPropertyName("refBillPerson")]   public string RefBillPerson   { get; set; } = string.Empty;
    [JsonPropertyName("refBillNo")]       public string RefBillNo       { get; set; } = string.Empty;
    [JsonPropertyName("storeId")]         public NamedRef? Store        { get; set; }
    [JsonPropertyName("summary")]         public PurchaseSummaryDto Summary { get; set; } = new();
}

file class PurchaseSummaryDto
{
    [JsonPropertyName("taxableAmount")]         public decimal TaxableAmount         { get; set; }
    [JsonPropertyName("gstAmount")]             public decimal GstAmount             { get; set; }
    [JsonPropertyName("discountAmount")]        public decimal DiscountAmount        { get; set; }
    [JsonPropertyName("overallDiscountPercent")] public decimal OverallDiscountPercent { get; set; }
    [JsonPropertyName("overallDiscountAmount")] public decimal OverallDiscountAmount { get; set; }
    [JsonPropertyName("freightCharges")]        public decimal FreightCharges        { get; set; }
    [JsonPropertyName("roundOff")]              public decimal RoundOff              { get; set; }
    [JsonPropertyName("finalAmount")]           public decimal FinalAmount           { get; set; }
    [JsonPropertyName("grandTotal")]            public decimal GrandTotal            { get; set; }
}

// ── Purchase detail API response (sendSuccess: { success, data:{...,items:[]} }) ──
file class PurchaseDetailResponse
{
    [JsonPropertyName("success")] public bool Success { get; set; }
    [JsonPropertyName("data")]    public PurchaseDetailDto? Data { get; set; }
}

file class PurchaseDetailDto
{
    [JsonPropertyName("_id")]                 public string Id              { get; set; } = string.Empty;
    [JsonPropertyName("referenceNumber")]     public string ReferenceNumber { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] [JsonPropertyName("billDate")]            public DateTime BillDate      { get; set; }
    [JsonPropertyName("billType")]            public string BillType        { get; set; } = string.Empty;
    [JsonPropertyName("paymentMethod")]       public string PaymentMethod   { get; set; } = string.Empty;
    [JsonPropertyName("paymentStatus")]       public string? PaymentStatus  { get; set; }
    [JsonPropertyName("paidAmount")]          public decimal PaidAmount     { get; set; }
    [JsonPropertyName("paymentHistory")]      public List<FranchisePaymentLeg> PaymentHistory { get; set; } = new();
    [JsonPropertyName("status")]              public string Status          { get; set; } = string.Empty;
    [JsonPropertyName("supplierName")]        public string SupplierName    { get; set; } = string.Empty;
    [JsonPropertyName("supplierMarathiName")] public string SupplierMarathiName { get; set; } = string.Empty;
    [JsonPropertyName("supplierAddress")]     public string SupplierAddress { get; set; } = string.Empty;
    [JsonPropertyName("supplierMobile")]      public string SupplierMobile  { get; set; } = string.Empty;
    [JsonPropertyName("supplierGstin")]       public string SupplierGstin   { get; set; } = string.Empty;
    [JsonPropertyName("gstStateType")]        public string GstStateType    { get; set; } = string.Empty;
    [JsonPropertyName("refBillPerson")]       public string RefBillPerson   { get; set; } = string.Empty;
    [JsonPropertyName("refBillNo")]           public string RefBillNo       { get; set; } = string.Empty;
    [JsonPropertyName("summary")]             public PurchaseSummaryDto Summary { get; set; } = new();
    [JsonPropertyName("items")]               public List<PurchaseDetailItemDto> Items { get; set; } = new();
}

file class PurchaseDetailItemDto
{
    [JsonPropertyName("productId")]      public PurchaseItemProductDto? Product { get; set; }
    [JsonPropertyName("qty")]            public decimal Qty             { get; set; }
    [JsonPropertyName("freeQty")]        public decimal FreeQty         { get; set; }
    [JsonPropertyName("mrp")]            public decimal Mrp             { get; set; }
    [JsonPropertyName("rateWithoutGST")] public decimal RateWithoutGST  { get; set; }
    [JsonPropertyName("rateWithGST")]    public decimal RateWithGST     { get; set; }
    [JsonPropertyName("gstPercent")]     public decimal GstPercent      { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("discountAmount")] public decimal DiscountAmount  { get; set; }
    [JsonPropertyName("retailRate")]     public decimal RetailRate      { get; set; }
    [JsonPropertyName("wholesaleRate")]  public decimal WholesaleRate   { get; set; }
    [JsonPropertyName("taxableAmount")]  public decimal TaxableAmount   { get; set; }
    [JsonPropertyName("totalAmount")]    public decimal TotalAmount     { get; set; }
}

file class PurchaseItemProductDto
{
    [JsonPropertyName("_id")]     public string Id      { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name    { get; set; } = string.Empty;
    [JsonPropertyName("unit")]    public string Unit    { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
}

public class PurchaseService : IPurchaseService
{
    private readonly HttpClient _http;

    public PurchaseService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<ApiResponse<PurchaseInvoice>> CreateAsync(CreatePurchaseRequest request)
    {
        var resp = await _http.PostAsJsonAsync("purchases", request);

        // Server rejected (validation / conflict / auth) — surface its message.
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body — keep generic message */ }
            return new ApiResponse<PurchaseInvoice> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }

        // 201 Created — the purchase IS saved. Body parse is best-effort only;
        // a deserialization hiccup must NOT block the form reset.
        try
        {
            var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PurchaseInvoice>>();
            if (parsed != null) { parsed.Success = true; return parsed; }
        }
        catch { /* fall through — treat 201 as success regardless */ }

        return new ApiResponse<PurchaseInvoice> { Success = true, StatusCode = (int)resp.StatusCode };
    }

    public async Task<PurchaseInvoice?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<PurchaseDetailResponse>($"purchases/{id}");
        var d = resp?.Data;
        if (d == null) return null;

        return new PurchaseInvoice
        {
            Id              = d.Id,
            BillNo          = d.ReferenceNumber,
            BillDate        = d.BillDate,
            BillType        = PurchaseBillTypeLabel.From(d.PaymentMethod, d.PaymentStatus),
            Status          = string.IsNullOrEmpty(d.Status) ? "confirmed" : d.Status,
            StateType       = string.IsNullOrEmpty(d.GstStateType) ? "Within State" : d.GstStateType,
            SupplierName        = d.SupplierName,
            SupplierMarathiName = d.SupplierMarathiName,
            SupplierAddress = d.SupplierAddress,
            SupplierMobile  = d.SupplierMobile,
            SupplierGstin   = d.SupplierGstin,
            RefBillPerson   = d.RefBillPerson,
            RefBillNo       = d.RefBillNo,
            TaxableAmount   = d.Summary.TaxableAmount,
            GstAmount       = d.Summary.GstAmount,
            TotalDiscount   = d.Summary.DiscountAmount + d.Summary.OverallDiscountAmount,
            LineDiscountPercent = d.Summary.OverallDiscountPercent,
            LineDiscountAmount  = d.Summary.OverallDiscountAmount,
            FreightCharges  = d.Summary.FreightCharges,
            RoundOff        = d.Summary.RoundOff,
            GrandTotal      = d.Summary.GrandTotal > 0 ? d.Summary.GrandTotal : d.Summary.FinalAmount,
            PaidAmount      = d.PaidAmount,
            PaymentStatus   = d.PaymentStatus ?? string.Empty,
            PaymentLegs     = d.PaymentHistory,
            Items = d.Items.Select((it, idx) => new PurchaseInvoiceItem
            {
                No              = idx + 1,
                ProductId       = it.Product?.Id   ?? string.Empty,
                ProductName     = it.Product?.Name ?? string.Empty,
                Unit            = it.Product?.Unit ?? string.Empty,
                Qty             = it.Qty,
                FreeQty         = it.FreeQty,
                Mrp             = it.Mrp,
                GrossRate       = it.RateWithoutGST,
                TaxableRate     = PurchaseRateMath.NetTaxableRate(it.RateWithoutGST, it.DiscountPercent),
                RateWithGst     = PurchaseRateMath.NetRateWithGst(it.RateWithoutGST, it.DiscountPercent, it.GstPercent),
                GstPercent      = it.GstPercent,
                DiscountPercent = it.DiscountPercent,
                DiscountAmount  = it.DiscountAmount,
                RetailRate      = it.RetailRate,
                WholesaleRate   = it.WholesaleRate,
                TotalTaxable    = it.TaxableAmount,
                TotalAmount     = it.TotalAmount,
            }).ToList(),
        };
    }

    public async Task<PagedResponse<PurchaseInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50)
    {
        // Backend reads startDate/endDate (inclusive day bounds) and `limit`.
        var url = $"purchases?page={page}&limit={pageSize}";
        if (from.HasValue) url += $"&startDate={from.Value:yyyy-MM-dd}T00:00:00.000";
        if (to.HasValue)   url += $"&endDate={to.Value:yyyy-MM-dd}T23:59:59.999";

        var resp  = await _http.GetFromJsonAsync<PurchaseListResponse>(url);
        // Map each backend list row (nested summary + denormalised supplier) to the flat desktop model.
        var items = (resp?.Data ?? new List<PurchaseListItemDto>()).Select(d => new PurchaseInvoice
        {
            Id              = d.Id,
            BillNo          = d.ReferenceNumber,
            BillDate        = d.BillDate,
            BillType        = PurchaseBillTypeLabel.From(d.PaymentMethod, d.PaymentStatus),
            Status          = string.IsNullOrEmpty(d.Status) ? "confirmed" : d.Status,
            StateType       = string.IsNullOrEmpty(d.GstStateType) ? "Within State" : d.GstStateType,
            SupplierName    = d.SupplierName,
            SupplierAddress = d.SupplierAddress,
            SupplierMobile  = d.SupplierMobile,
            SupplierGstin   = d.SupplierGstin,
            RefBillPerson   = d.RefBillPerson,
            RefBillNo       = d.RefBillNo,
            TaxableAmount   = d.Summary.TaxableAmount,
            TotalDiscount   = d.Summary.DiscountAmount + d.Summary.OverallDiscountAmount,
            FreightCharges  = d.Summary.FreightCharges,
            RoundOff        = d.Summary.RoundOff,
            GrandTotal      = d.Summary.FinalAmount,
        }).ToList();

        return new PagedResponse<PurchaseInvoice>
        {
            Items      = items,
            TotalCount = resp?.Pagination?.Total ?? items.Count,
            Page       = resp?.Pagination?.Page  ?? page,
            PageSize   = resp?.Pagination?.Limit ?? pageSize,
        };
    }

    public async Task<PagedResponse<PurchaseInvoice>> GetReportAsync(ReportQuery query)
    {
        // Purchase list reads startDate/endDate (timestamped) and matches `search`
        // against the reference (bill) number. Store scope is enforced server-side
        // from the caller's token; the storeId filter is honoured for super admins.
        var url   = "purchases".AppendCommonFilters(query, "startDate", "endDate", dateWithTime: true);
        var resp  = await _http.GetWithFyAsync<PurchaseListResponse>(url, query.FinancialYearId);
        var items = (resp?.Data ?? new List<PurchaseListItemDto>()).Select(d => new PurchaseInvoice
        {
            Id               = d.Id,
            BillNo           = d.ReferenceNumber,
            BillDate         = d.BillDate,
            BillType         = PurchaseBillTypeLabel.From(d.PaymentMethod, d.PaymentStatus),
            Status           = string.IsNullOrEmpty(d.Status) ? "confirmed" : d.Status,
            StateType        = string.IsNullOrEmpty(d.GstStateType) ? "Within State" : d.GstStateType,
            SupplierName     = d.SupplierName,
            SupplierMobile   = d.SupplierMobile,
            SupplierGstin    = d.SupplierGstin,
            RefBillPerson    = d.RefBillPerson,
            RefBillNo        = d.RefBillNo,
            StoreDisplayName = d.Store?.Name ?? "Central (Warehouse)",
            TaxableAmount    = d.Summary.TaxableAmount,
            GstAmount        = d.Summary.GstAmount,
            TotalDiscount    = d.Summary.DiscountAmount + d.Summary.OverallDiscountAmount,
            FreightCharges   = d.Summary.FreightCharges,
            RoundOff         = d.Summary.RoundOff,
            GrandTotal       = d.Summary.GrandTotal > 0 ? d.Summary.GrandTotal : d.Summary.FinalAmount,
        }).ToList();

        return new PagedResponse<PurchaseInvoice>
        {
            Items      = items,
            TotalCount = resp?.Pagination?.Total ?? items.Count,
            Page       = resp?.Pagination?.Page  ?? query.Page,
            PageSize   = resp?.Pagination?.Limit ?? query.PageSize,
        };
    }

    public async Task<PurchaseReportSummary> GetSummaryAsync(ReportQuery query)
    {
        // Same filter set as the list (AppendCommonFilters) so header ⇄ rows agree.
        var url  = "purchases/summary".AppendCommonFilters(query, "startDate", "endDate", dateWithTime: true);
        var resp = await _http.GetWithFyAsync<ApiResponse<PurchaseReportSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new PurchaseReportSummary();
    }

    public async Task<ApiResponse<PurchaseInvoice>> UpdateAsync(PurchaseInvoice invoice)
    {
        var resp = await _http.PutAsJsonAsync($"purchases/{invoice.Id}", invoice);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<PurchaseInvoice>>() ?? new ApiResponse<PurchaseInvoice> { Success = false };
    }

    public async Task<ApiResponse<object>> CancelAsync(string id)
    {
        var resp = await _http.PostAsync($"purchases/{Uri.EscapeDataString(id)}/cancel", null);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<object> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        if (parsed != null) { parsed.Success = true; return parsed; }
        return new ApiResponse<object> { Success = true, StatusCode = (int)resp.StatusCode };
    }

    public async Task<List<Supplier>> SearchSuppliersAsync(string query)
    {
        var url  = $"parties?type=supplier&search={Uri.EscapeDataString(query)}&limit=20";
        var resp = await _http.GetFromJsonAsync<PartyPagedResponse>(url);
        return resp?.Data?.Select(p => new Supplier
        {
            Id          = p.Id,
            EnglishName = p.Name,
            Mobile      = p.Mobile,
            Gstin       = p.Gstin,
            Address     = p.Address.Billing.FullAddress,
            StateType   = "Within State",
            IsActive    = p.IsActive,
        }).ToList() ?? new List<Supplier>();
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>("purchases/next-billno");
        return resp?.Data ?? string.Empty;
    }
}

/// <summary>
/// Per-unit purchase rates after line discount. The server stores the GROSS rate in
/// rateWithoutGST/rateWithGST (before discount) with discountPercent kept separately; this
/// mirrors the entry-screen maths so loaded bills show the same net rates they were keyed with.
/// TODO: purchases saved before the DSK-19 fix hold a NET rateWithoutGST plus discountPercent;
/// honour a server calcVersion/legacy marker here once one is exposed (not guessed).
/// </summary>
public static class PurchaseRateMath
{
    public static decimal NetTaxableRate(decimal grossRate, decimal discountPercent) =>
        grossRate - Math.Round(grossRate * discountPercent / 100m, 4);

    public static decimal NetRateWithGst(decimal grossRate, decimal discountPercent, decimal gstPercent) =>
        Math.Round(NetTaxableRate(grossRate, discountPercent) * (1m + gstPercent / 100m), 2);
}
