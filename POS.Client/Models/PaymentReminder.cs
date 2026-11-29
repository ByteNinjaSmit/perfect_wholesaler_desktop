using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// One customer who owes money, from <c>GET /payment-reminders/overdue</c>.
/// Balance is always &gt; 0 (the amount the customer owes us).
/// </summary>
public class OverdueCustomer
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("balance")] public decimal Balance { get; set; }
    [JsonPropertyName("lastEntryAt")] public DateTime? LastEntryAt { get; set; }
    [JsonPropertyName("daysSinceLastEntry")] public int? DaysSinceLastEntry { get; set; }
    [JsonPropertyName("lastReminderAt")] public DateTime? LastReminderAt { get; set; }
    [JsonPropertyName("lastReminderStatus")] public string? LastReminderStatus { get; set; }
}

/// <summary>Body of <c>POST /payment-reminders/send</c>.</summary>
public class SendReminderRequest
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
}

/// <summary>Result of <c>POST /payment-reminders/send</c>.</summary>
public class SendReminderResult
{
    [JsonPropertyName("sent")] public bool Sent { get; set; }
    [JsonPropertyName("skipped")] public bool? Skipped { get; set; }
    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("dryRun")] public bool? DryRun { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
}

/// <summary>
/// Body of <c>POST /payment-reminders/send-bulk</c>. Optional members are omitted
/// (never sent as JSON null) — the server's Zod validation rejects null.
/// </summary>
public class SendBulkRemindersRequest
{
    [JsonPropertyName("partyIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? PartyIds { get; set; }

    [JsonPropertyName("minAmount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? MinAmount { get; set; }

    [JsonPropertyName("minDays")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MinDays { get; set; }
}

/// <summary>Per-customer outcome inside a bulk send.</summary>
public class BulkReminderItemResult
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
}

/// <summary>Result of <c>POST /payment-reminders/send-bulk</c>.</summary>
public class SendBulkRemindersResult
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("sent")] public int Sent { get; set; }
    [JsonPropertyName("skipped")] public int Skipped { get; set; }
    [JsonPropertyName("failed")] public int Failed { get; set; }
    [JsonPropertyName("dryRun")] public bool DryRun { get; set; }
    [JsonPropertyName("results")] public List<BulkReminderItemResult> Results { get; set; } = new();
}

/// <summary>One logged reminder from <c>GET /payment-reminders/history</c>.</summary>
public class PaymentReminderHistoryEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("balance")] public decimal? Balance { get; set; }
    [JsonPropertyName("createdAt")] public DateTime? CreatedAt { get; set; }
}

/// <summary>Page envelope inside <c>data</c> of <c>GET /payment-reminders/history</c>.</summary>
public class PaymentReminderHistoryPage
{
    [JsonPropertyName("items")] public List<PaymentReminderHistoryEntry> Items { get; set; } = new();
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("page")] public int Page { get; set; }
    [JsonPropertyName("limit")] public int Limit { get; set; }
}
