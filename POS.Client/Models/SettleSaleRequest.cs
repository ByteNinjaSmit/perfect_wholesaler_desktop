using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Payload for POST /sales/:id/settle — records money received against an
/// outstanding credit sale. <see cref="AccountId"/> pins the Cash &amp; Bank
/// account the money lands in; when omitted the server auto-routes by method
/// (cash → the sale's store drawer).
/// </summary>
public class SettleSaleRequest
{
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <summary>cash | upi | bank | card (never credit).</summary>
    [JsonPropertyName("method")]
    public string Method { get; set; } = "cash";

    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;
}
