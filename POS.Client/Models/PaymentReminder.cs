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

/// <summary>Status values the server writes on a reminder log (<c>ReminderLog.status</c>).</summary>
public static class PaymentReminderStatus
{
    public const string Sent = "sent";
    public const string Skipped = "skipped";
    public const string Failed = "failed";
    public const string DryRun = "dry_run";
}

/// <summary>One logged reminder attempt from <c>GET /payment-reminders/history</c> (server <c>ReminderLog</c>).</summary>
public class PaymentReminderHistoryEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("businessId")] public string? BusinessId { get; set; }
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("partyName")] public string PartyName { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;

    /// <summary>Outstanding amount at the time of the attempt.</summary>
    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    [JsonPropertyName("templateName")] public string? TemplateName { get; set; }
    [JsonPropertyName("channel")] public string? Channel { get; set; }

    /// <summary>"sent" | "skipped" | "failed" | "dry_run" (see <see cref="PaymentReminderStatus"/>).</summary>
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;

    /// <summary>Why it was skipped: "nothing-due" | "no-mobile" | "cooldown" | ...</summary>
    [JsonPropertyName("skipReason")] public string? SkipReason { get; set; }

    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }

    /// <summary>"manual" | "bulk" | "scheduled".</summary>
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;

    [JsonPropertyName("triggeredBy")] public string? TriggeredBy { get; set; }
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
