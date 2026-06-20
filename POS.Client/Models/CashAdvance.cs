using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Cash advance / loan to a staff member or party (modules/cash-advances).</summary>
public class CashAdvance
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? StoreRef { get; set; }

    [JsonPropertyName("counterpartyType")] public string CounterpartyType { get; set; } = "staff";
    [JsonPropertyName("counterpartyId")] public string CounterpartyId { get; set; } = string.Empty;
    [JsonPropertyName("counterpartyName")] public string CounterpartyName { get; set; } = string.Empty;

    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("amountReturned")] public decimal AmountReturned { get; set; }
    [JsonPropertyName("amountPending")] public decimal AmountPending { get; set; }

    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";
    [JsonPropertyName("issueDate")] public string? IssueDate { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "open";
    [JsonPropertyName("repayments")] public List<AdvanceRepayment> Repayments { get; set; } = new();
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("createdAt")] public string? CreatedAt { get; set; }

    [JsonIgnore] public string TypeLabel => CounterpartyType == "party" ? "Party" : "Staff";
    [JsonIgnore] public string StatusLabel => Constants.StaffEnums.AdvanceStatusLabel(Status);
    [JsonIgnore] public string IssueDateLabel => FormatDate(IssueDate);
    [JsonIgnore] public bool CanRepay => Status == "open" || Status == "partial";
    [JsonIgnore] public bool CanCancel => Status != "settled" && Status != "cancelled";

    private static string FormatDate(string? iso) =>
        DateTime.TryParse(iso, out var d) ? d.ToLocalTime().ToString("dd-MMM-yyyy") : "—";
}

public class AdvanceRepayment
{
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("date")] public string? Date { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
}

/// <summary>Aggregated advance stats (GET /cash-advances/stats).</summary>
public class AdvanceStats
{
    [JsonPropertyName("totalGiven")] public decimal TotalGiven { get; set; }
    [JsonPropertyName("totalReturned")] public decimal TotalReturned { get; set; }
    [JsonPropertyName("totalPending")] public decimal TotalPending { get; set; }
    [JsonPropertyName("openCount")] public int OpenCount { get; set; }
    [JsonPropertyName("partialCount")] public int PartialCount { get; set; }
    [JsonPropertyName("settledCount")] public int SettledCount { get; set; }
}
