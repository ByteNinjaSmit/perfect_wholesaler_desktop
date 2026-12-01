using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class AuditActor
{
    [JsonPropertyName("userId")] public string? UserId { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("username")] public string Username { get; set; } = string.Empty;
    [JsonPropertyName("email")] public string Email { get; set; } = string.Empty;
    [JsonPropertyName("roleId")] public string? RoleId { get; set; }
    [JsonPropertyName("roleName")] public string RoleName { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }

    [JsonIgnore] public string Display => string.IsNullOrWhiteSpace(Name) ? Username : Name;
}

public class AuditEntity
{
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
}

public class AuditSource
{
    [JsonPropertyName("ip")] public string Ip { get; set; } = string.Empty;
    [JsonPropertyName("userAgent")] public string UserAgent { get; set; } = string.Empty;
    [JsonPropertyName("client")] public string Client { get; set; } = string.Empty;
    [JsonPropertyName("clientVersion")] public string ClientVersion { get; set; } = string.Empty;
    [JsonPropertyName("requestId")] public string RequestId { get; set; } = string.Empty;
}

public class AuditChange
{
    [JsonPropertyName("field")] public string Field { get; set; } = string.Empty;
    [JsonPropertyName("before")] public object? Before { get; set; }
    [JsonPropertyName("after")] public object? After { get; set; }

    [JsonIgnore] public string BeforeDisplay => FormatValue(Before);
    [JsonIgnore] public string AfterDisplay => FormatValue(After);
    [JsonIgnore] public bool IsModified => !string.Equals(BeforeDisplay, AfterDisplay, StringComparison.Ordinal);
    [JsonIgnore] public bool IsRedacted => BeforeDisplay == "***" || AfterDisplay == "***";

    private static string FormatValue(object? v)
    {
        if (v == null) return "—";
        if (v is JsonElement el)
        {
            return el.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => "—",
                JsonValueKind.String => el.GetString() ?? "—",
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => el.GetRawText(),
                _ => el.GetRawText()
            };
        }
        return v.ToString() ?? "—";
    }
}

public class AuditLogListItem
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;

    [JsonPropertyName("occurredAt")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime OccurredAt { get; set; }

    [JsonPropertyName("istDate")] public string IstDate { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("actor")] public AuditActor Actor { get; set; } = new();
    [JsonPropertyName("action")] public string Action { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("entity")] public AuditEntity Entity { get; set; } = new();
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("changeCount")] public int ChangeCount { get; set; }
    [JsonPropertyName("summary")] public string Summary { get; set; } = string.Empty;

    // Display helpers for grid
    [JsonIgnore] public string TimeDisplay => OccurredAt.ToString("dd-MM-yyyy hh:mm tt");
    [JsonIgnore] public string UserName => Actor.Display;
    [JsonIgnore] public string UserRole => Actor.RoleName;
    [JsonIgnore] public string EntityType => Entity.Type;
    [JsonIgnore] public string RefNo => string.IsNullOrWhiteSpace(Entity.RefNo) ? Entity.Label : Entity.RefNo;
    [JsonIgnore] public string AmountDisplay => Amount.HasValue ? $"₹ {Amount.Value:N2}" : "—";
    [JsonIgnore] public string StoreName { get; set; } = string.Empty;
}

public class AuditLogDetail
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("businessId")] public string BusinessId { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("actor")] public AuditActor Actor { get; set; } = new();
    [JsonPropertyName("action")] public string Action { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("entity")] public AuditEntity Entity { get; set; } = new();
    [JsonPropertyName("changes")] public List<AuditChange> Changes { get; set; } = new();
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("meta")] public Dictionary<string, object>? Meta { get; set; }
    [JsonPropertyName("source")] public AuditSource Source { get; set; } = new();

    [JsonPropertyName("occurredAt")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime OccurredAt { get; set; }

    [JsonPropertyName("istDate")] public string IstDate { get; set; } = string.Empty;
    [JsonPropertyName("createdAt")] public DateTime CreatedAt { get; set; }

    [JsonIgnore] public string TimeDisplay => OccurredAt.ToString("dd-MM-yyyy hh:mm tt");
    [JsonIgnore] public string ClientDisplay => $"{Source.Client} {Source.ClientVersion} ({Source.Ip})";
    [JsonIgnore] public string EntityDisplay => $"{Entity.Type}: {(string.IsNullOrEmpty(Entity.RefNo) ? Entity.Label : Entity.RefNo)}";
}

public class AuditMetaAction
{
    [JsonPropertyName("value")] public string Value { get; set; } = string.Empty;
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    public override string ToString() => Label;
}

public class AuditMetaResponse
{
    [JsonPropertyName("actions")] public List<AuditMetaAction> Actions { get; set; } = new();
    [JsonPropertyName("categories")] public List<string> Categories { get; set; } = new();
    [JsonPropertyName("entityTypes")] public List<string> EntityTypes { get; set; } = new();
}

public class AuditLogQuery
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? StoreId { get; set; }
    public string? UserId { get; set; }
    public string? Action { get; set; }
    public string? Category { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 50;
    public string Sort { get; set; } = "occurredAt:desc";
}
