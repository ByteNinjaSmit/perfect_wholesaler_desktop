using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Payload for POST /sales/:id/settle — records money received against an
/// outstanding credit sale. Either a single leg (<see cref="Amount"/> +
/// <see cref="Method"/>) or a split across several accounts via
/// <see cref="Legs"/> (e.g. part cash + part UPI). Each leg pins the Cash &amp;
/// Bank account the money lands in via <see cref="SettleLeg.AccountId"/>.
/// </summary>
public class SettleSaleRequest
{
    [JsonPropertyName("amount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Amount { get; set; }

    /// <summary>cash | upi | bank | card (never credit).</summary>
    [JsonPropertyName("method")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Method { get; set; }

    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    /// <summary>Split legs. When set, the server ignores the single-leg fields.</summary>
    [JsonPropertyName("legs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SettleLeg>? Legs { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;
}

/// <summary>One money-in leg (one account) of a settlement.</summary>
public class SettleLeg
{
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <summary>cash | upi | bank | card (never credit).</summary>
    [JsonPropertyName("method")]
    public string Method { get; set; } = "cash";

    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }
}
