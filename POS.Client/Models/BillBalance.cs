using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Reply of <c>GET /ledger/bill-balance</c>.</summary>
public sealed class BillBalance
{
    [JsonPropertyName("available")] public bool Available { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("previousBalance")] public decimal PreviousBalance { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }

    public static BillBalance Unavailable(string reason) => new() { Reason = reason };
}
