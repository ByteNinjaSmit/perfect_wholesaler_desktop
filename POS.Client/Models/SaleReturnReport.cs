using System.Text.Json.Serialization;
using POS.Client.Constants;

namespace POS.Client.Models;

/// <summary>One return row of GET /reports/sale-returns (All / Refunds / Exchanges / Exchange Dues tabs).</summary>
public class SaleReturnReportRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))]
    [JsonPropertyName("returnDate")] public DateTime ReturnDate { get; set; }
    [JsonPropertyName("referenceNumber")] public string ReferenceNumber { get; set; } = string.Empty;
    [JsonPropertyName("originalSaleId")] public string? OriginalSaleId { get; set; }
    [JsonPropertyName("originalBillNo")] public string OriginalBillNo { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string StoreName { get; set; } = string.Empty;
    [JsonPropertyName("customerName")] public string CustomerName { get; set; } = string.Empty;
    [JsonPropertyName("customerMobile")] public string CustomerMobile { get; set; } = string.Empty;
    [JsonPropertyName("returnMode")] public string ReturnMode { get; set; } = string.Empty;
    [JsonPropertyName("returnType")] public string ReturnType { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("exchangeQty")] public decimal ExchangeQty { get; set; }
    [JsonPropertyName("returnValue")] public decimal ReturnValue { get; set; }
    [JsonPropertyName("exchangeValue")] public decimal ExchangeValue { get; set; }
    [JsonPropertyName("priceDifference")] public decimal PriceDifference { get; set; }
    [JsonPropertyName("settlementType")] public string SettlementType { get; set; } = string.Empty;
    [JsonPropertyName("settlementDirection")] public string SettlementDirection { get; set; } = string.Empty;
    [JsonPropertyName("settlementAmount")] public decimal SettlementAmount { get; set; }
    [JsonPropertyName("settlementLabel")] public string SettlementLabel { get; set; } = string.Empty;
    [JsonPropertyName("refundCash")] public decimal RefundCash { get; set; }
    [JsonPropertyName("refundBank")] public decimal RefundBank { get; set; }
    [JsonPropertyName("refundWallet")] public decimal RefundWallet { get; set; }
    [JsonPropertyName("refundAdjustNext")] public decimal RefundAdjustNext { get; set; }
    [JsonPropertyName("refundPending")] public decimal RefundPending { get; set; }
    [JsonPropertyName("collectCash")] public decimal CollectCash { get; set; }
    [JsonPropertyName("collectBank")] public decimal CollectBank { get; set; }
    [JsonPropertyName("collectWallet")] public decimal CollectWallet { get; set; }
    [JsonPropertyName("dueRaised")] public decimal DueRaised { get; set; }
    [JsonPropertyName("dueReceived")] public decimal DueReceived { get; set; }
    [JsonPropertyName("dueBalance")] public decimal DueBalance { get; set; }
    [JsonPropertyName("settlementStatus")] public string SettlementStatus { get; set; } = SaleReturnReportConstants.SettlementStatusNone;
    [JsonPropertyName("ageDays")] public int AgeDays { get; set; }
    [JsonPropertyName("countsTowardTotals")] public bool CountsTowardTotals { get; set; } = true;

    [JsonIgnore] public string ModeLabel => SaleReturnReportConstants.ModeLabel(ReturnMode);
    [JsonIgnore] public bool IsCancelled => !CountsTowardTotals;
    /// <summary>Due / Partly received / Settled / — (live, from Dues &amp; Receipts).</summary>
    [JsonIgnore] public string SettlementStatusText => SaleReturnReportConstants.SettlementStatusLabel(SettlementStatus);
    /// <summary>Refunded / credited to the customer (any channel).</summary>
    [JsonIgnore] public decimal RefundTotal => RefundCash + RefundBank + RefundWallet + RefundAdjustNext + RefundPending;
    /// <summary>Exchange difference collected now (cash + UPI + store credit).</summary>
    [JsonIgnore] public decimal CollectedTotal => CollectCash + CollectBank + CollectWallet;
    /// <summary>An exchange due still open on a linked original bill — can be received now.</summary>
    [JsonIgnore] public bool HasOpenDue =>
        CountsTowardTotals && DueBalance > SaleReturnReportConstants.MoneyEpsilon && !string.IsNullOrWhiteSpace(OriginalSaleId);
}

/// <summary>One customer row of the Store Credit tab.</summary>
public class SaleReturnCreditRow
{
    [JsonPropertyName("customerKey")] public string CustomerKey { get; set; } = string.Empty;
    [JsonPropertyName("customerName")] public string CustomerName { get; set; } = string.Empty;
    [JsonPropertyName("customerMobile")] public string CustomerMobile { get; set; } = string.Empty;
    [JsonPropertyName("returns")] public int Returns { get; set; }
    [JsonPropertyName("walletIssued")] public decimal WalletIssued { get; set; }
    [JsonPropertyName("adjustNextIssued")] public decimal AdjustNextIssued { get; set; }
    [JsonPropertyName("issued")] public decimal Issued { get; set; }
    [JsonPropertyName("consumed")] public decimal Consumed { get; set; }
    [JsonPropertyName("currentBalance")] public decimal CurrentBalance { get; set; }
    [JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))]
    [JsonPropertyName("lastReturnDate")] public DateTime LastReturnDate { get; set; }
}

public class SaleReturnReturnsSummary
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("cancelledCount")] public int CancelledCount { get; set; }
    [JsonPropertyName("cancelledValue")] public decimal CancelledValue { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("itemLines")] public int ItemLines { get; set; }
    [JsonPropertyName("returnValue")] public decimal ReturnValue { get; set; }
    [JsonPropertyName("netReturnValue")] public decimal NetReturnValue { get; set; }
}

public class SaleReturnRefundSummary
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("cash")] public decimal Cash { get; set; }
    [JsonPropertyName("bankUpi")] public decimal BankUpi { get; set; }
    [JsonPropertyName("storeCredit")] public decimal StoreCredit { get; set; }
    [JsonPropertyName("adjustNext")] public decimal AdjustNext { get; set; }
    [JsonPropertyName("pending")] public decimal Pending { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }
}

public class SaleReturnExchangeSummary
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("evenCount")] public int EvenCount { get; set; }
    [JsonPropertyName("withDiffCount")] public int WithDiffCount { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("exchangeValue")] public decimal ExchangeValue { get; set; }
    [JsonPropertyName("collectedCash")] public decimal CollectedCash { get; set; }
    [JsonPropertyName("collectedBankUpi")] public decimal CollectedBankUpi { get; set; }
    [JsonPropertyName("collectedStoreCredit")] public decimal CollectedStoreCredit { get; set; }
    [JsonPropertyName("collectedTotal")] public decimal CollectedTotal { get; set; }
    [JsonPropertyName("dueRaised")] public decimal DueRaised { get; set; }
    [JsonPropertyName("dueReceived")] public decimal DueReceived { get; set; }
    [JsonPropertyName("dueOutstanding")] public decimal DueOutstanding { get; set; }
}

public class SaleReturnCashBankSummary
{
    [JsonPropertyName("cashOut")] public decimal CashOut { get; set; }
    [JsonPropertyName("cashIn")] public decimal CashIn { get; set; }
    [JsonPropertyName("netCash")] public decimal NetCash { get; set; }
    [JsonPropertyName("bankOut")] public decimal BankOut { get; set; }
    [JsonPropertyName("bankIn")] public decimal BankIn { get; set; }
    [JsonPropertyName("netBank")] public decimal NetBank { get; set; }
}

public class SaleReturnReportSummary
{
    [JsonPropertyName("returns")] public SaleReturnReturnsSummary Returns { get; set; } = new();
    [JsonPropertyName("refunds")] public SaleReturnRefundSummary Refunds { get; set; } = new();
    [JsonPropertyName("exchanges")] public SaleReturnExchangeSummary Exchanges { get; set; } = new();
    [JsonPropertyName("cashBank")] public SaleReturnCashBankSummary CashBank { get; set; } = new();
}

/// <summary>GET /reports/sale-returns response.</summary>
public class SaleReturnReportResult
{
    [JsonPropertyName("view")] public string View { get; set; } = SaleReturnReportConstants.ViewAll;
    [JsonPropertyName("rows")] public List<SaleReturnReportRow> Rows { get; set; } = new();
    [JsonPropertyName("creditRows")] public List<SaleReturnCreditRow> CreditRows { get; set; } = new();
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;
    [JsonPropertyName("summary")] public SaleReturnReportSummary Summary { get; set; } = new();
}
