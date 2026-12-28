using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

/// <summary>Filters of the bills list and of the change history. Dates are yyyy-MM-dd; null values are left out.</summary>
public sealed record CorrectionQuery(
    string? Type = null, string? Search = null, string? StoreId = null,
    string? DateFrom = null, string? DateTo = null, string? Tender = null);

public sealed class CorrectionLegRequest
{
    [JsonPropertyName("accountId")] public string AccountId { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

public sealed class CorrectionGroupRequest
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("legs")] public List<CorrectionLegRequest> Legs { get; set; } = new();
}

/// <summary>POST /payment-corrections/bills/:type/:id. Every group of the bill is sent.</summary>
public sealed class SavePaymentCorrectionRequest
{
    [JsonPropertyName("version")] public string Version { get; set; } = string.Empty;
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("groups")] public List<CorrectionGroupRequest> Groups { get; set; } = new();
}
