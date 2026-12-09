using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Result of POST warehouse-sales/{id}/whatsapp-receipt: whether the receipt went out, plus a user-facing message.</summary>
public class WhatsAppResendResult
{
    [JsonPropertyName("sent")]
    public bool Sent { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    public WhatsAppResendResult() { }

    public WhatsAppResendResult(bool sent, string message)
    {
        Sent = sent;
        Message = message;
    }
}
