using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Monthly sales incentive row (modules/staff-incentive).</summary>
public class StaffIncentive
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("staffId")] public StaffRef? StaffRef { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? StoreRef { get; set; }

    /// <summary>YYYY-MM the incentive applies to.</summary>
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;
    [JsonPropertyName("target")] public decimal Target { get; set; }
    [JsonPropertyName("achievement")] public decimal Achievement { get; set; }
    [JsonPropertyName("bonusPercent")] public decimal BonusPercent { get; set; }
    [JsonPropertyName("bonusFlat")] public decimal BonusFlat { get; set; }
    [JsonPropertyName("computedAmount")] public decimal ComputedAmount { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("settled")] public bool Settled { get; set; }
    [JsonPropertyName("settledAt")] public string? SettledAt { get; set; }
    [JsonPropertyName("createdAt")] public string? CreatedAt { get; set; }

    [JsonIgnore] public string StaffName => StaffRef?.Display ?? "—";
    [JsonIgnore] public string StoreName => StoreRef?.Name ?? "—";
    [JsonIgnore] public string StatusLabel => Settled ? "Settled" : "Pending";
    [JsonIgnore] public bool NotSettled => !Settled;
    [JsonIgnore]
    public string AchievementLabel =>
        Target > 0 ? $"{Achievement:N0} / {Target:N0} ({Achievement / Target * 100:N0}%)"
                   : $"{Achievement:N0}";
}
