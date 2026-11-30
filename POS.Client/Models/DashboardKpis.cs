using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Response of GET /dashboard/kpis (the <c>data</c> payload).</summary>
public class DashboardKpis
{
    [JsonPropertyName("sales")]            public DashboardKpiSales Sales { get; set; } = new();
    [JsonPropertyName("collectionsToday")] public decimal CollectionsToday { get; set; }
    [JsonPropertyName("purchasesToday")]   public DashboardKpiAmountCount PurchasesToday { get; set; } = new();
    [JsonPropertyName("topDebtors")]       public List<DashboardKpiDebtor> TopDebtors { get; set; } = new();
    [JsonPropertyName("deadStockValue")]   public decimal DeadStockValue { get; set; }
    [JsonPropertyName("lowStockCount")]    public int LowStockCount { get; set; }
}

public class DashboardKpiSales
{
    [JsonPropertyName("today")]     public DashboardKpiAmountCount Today { get; set; } = new();
    [JsonPropertyName("yesterday")] public DashboardKpiAmountCount Yesterday { get; set; } = new();
    /// <summary>Percent change vs yesterday; null / ignored when yesterday had no sales.</summary>
    [JsonPropertyName("changePct")] public decimal? ChangePct { get; set; }
}

public class DashboardKpiAmountCount
{
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("count")]  public int Count { get; set; }
}

public class DashboardKpiDebtor
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("balance")] public decimal Balance { get; set; }
}

/// <summary>Direction of a vs-yesterday delta; the view maps it to a colour.</summary>
public enum KpiDeltaKind
{
    None,
    Up,
    Down,
    Flat,
}

/// <summary>Flattened tile shown in the dashboard KPI row (built by the view model).</summary>
public class DashboardKpiTile
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string SubText { get; set; } = string.Empty;
    public string DeltaText { get; set; } = string.Empty;
    public KpiDeltaKind DeltaKind { get; set; } = KpiDeltaKind.None;
    /// <summary>Navigation key opened on click; null for a non-clickable tile.</summary>
    public string? NavigationKey { get; set; }
    public bool IsClickable => !string.IsNullOrEmpty(NavigationKey);
}

/// <summary>One row of the Top Debtors card (name + formatted balance).</summary>
public class DashboardDebtorRow
{
    public string Name { get; set; } = string.Empty;
    public string Balance { get; set; } = string.Empty;
}
