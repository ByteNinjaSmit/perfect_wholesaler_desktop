using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>One money-in event on a credit bill (at billing, or a later receipt).</summary>
public class CreditPaymentEvent
{
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    [JsonPropertyName("date")] public DateTime Date { get; set; }
    [JsonPropertyName("method")] public string Method { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = "bill";
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;

    [JsonIgnore] public bool IsReceipt => Kind == "settlement";
    [JsonIgnore] public bool IsCredit => Method == "credit";
    [JsonIgnore] public string DateText => Date.ToString("dd/MM/yyyy hh:mm tt");

    /// <summary>"Paid at billing" · "Left on credit" · "Received later".</summary>
    [JsonIgnore]
    public string Stage => IsCredit ? "Left on credit" : IsReceipt ? "Received later" : "Paid at billing";

    [JsonIgnore]
    public string MethodText => Method switch
    {
        "cash" => "Cash",
        "upi" => "UPI",
        "credit" => "Credit",
        "" => "—",
        var m => char.ToUpperInvariant(m[0]) + m[1..],
    };
}

/// <summary>A sale bill that was or is on credit (GET /reports/credit-sales row).</summary>
public class CreditSaleRow
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("billNo")] public string BillNo { get; set; } = string.Empty;
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    [JsonPropertyName("billDate")] public DateTime BillDate { get; set; }
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string StoreName { get; set; } = string.Empty;
    [JsonPropertyName("customerName")] public string CustomerName { get; set; } = string.Empty;
    [JsonPropertyName("customerMobile")] public string CustomerMobile { get; set; } = string.Empty;
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("paidAtBill")] public decimal PaidAtBill { get; set; }
    [JsonPropertyName("settledLater")] public decimal SettledLater { get; set; }
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    [JsonPropertyName("due")] public decimal Due { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("statusLabel")] public string StatusLabel { get; set; } = string.Empty;
    [JsonPropertyName("ageDays")] public int AgeDays { get; set; }
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    [JsonPropertyName("lastPaymentDate")] public DateTime? LastPaymentDate { get; set; }
    [JsonPropertyName("payments")] public List<CreditPaymentEvent> Payments { get; set; } = new();

    [JsonIgnore] public bool HasDue => Due > 0.01m;
    [JsonIgnore] public string LastPaymentText => LastPaymentDate?.ToString("dd/MM/yyyy") ?? "—";
    [JsonIgnore] public string CustomerDisplay =>
        string.IsNullOrWhiteSpace(CustomerMobile) ? CustomerName : $"{CustomerName} ({CustomerMobile})";
}

public class CreditSaleSummary
{
    [JsonPropertyName("bills")] public int Bills { get; set; }
    [JsonPropertyName("creditGiven")] public decimal CreditGiven { get; set; }
    [JsonPropertyName("received")] public decimal Received { get; set; }
    [JsonPropertyName("due")] public decimal Due { get; set; }
    [JsonPropertyName("dueBills")] public int DueBills { get; set; }
    [JsonPropertyName("settledBills")] public int SettledBills { get; set; }
}

public class CreditSaleReportResult
{
    [JsonPropertyName("rows")] public List<CreditSaleRow> Rows { get; set; } = new();
    [JsonPropertyName("summary")] public CreditSaleSummary Summary { get; set; } = new();
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;
}
