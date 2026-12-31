using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>One person a message is written for. Unknown figures stay null / empty.</summary>
public sealed class MessageRecipient
{
    /// <summary>The customer record; empty when there is none (then no payment reminder can be sent).</summary>
    public string CustomerId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Mobile { get; init; } = string.Empty;
    public decimal? Due { get; init; }
    public string LastBillNo { get; init; } = string.Empty;
    public DateTime? LastBillDate { get; init; }
    public string BillLink { get; init; } = string.Empty;
    public string StoreName { get; init; } = string.Empty;

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Mobile : Name;
}

/// <summary>A saved or standard message text. A standard one that was never changed has no <see cref="Id"/>.</summary>
public sealed class MessageTemplate
{
    [JsonPropertyName("id")] public string? Id { get; set; }

    [JsonPropertyName("key")] public string? Key { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("body")] public string Body { get; set; } = string.Empty;

    [JsonIgnore] public bool IsSaved => !string.IsNullOrEmpty(Id);
}

/// <summary>Body of POST / PUT /message-templates (unset members are left out: the server rejects null).</summary>
public sealed class SaveMessageTemplateRequest
{
    [JsonPropertyName("key")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Key { get; set; }

    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("body")] public string Body { get; set; } = string.Empty;
}
