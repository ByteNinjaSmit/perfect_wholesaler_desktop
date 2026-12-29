using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Money moved today, this month and last month (IST calendar).</summary>
public class CreditMoneyPeriods
{
    [JsonPropertyName("today")] public decimal Today { get; set; }
    [JsonPropertyName("thisMonth")] public decimal ThisMonth { get; set; }
    [JsonPropertyName("lastMonth")] public decimal LastMonth { get; set; }
}

/// <summary>One of the five largest accounts on a side.</summary>
public class CreditTopAccount
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
    [JsonPropertyName("ageDays")] public int? AgeDays { get; set; }

    [JsonIgnore] public string TypeLabel { get; set; } = string.Empty;
}

/// <summary>History money in / out of one calendar month ("YYYY-MM").</summary>
public class CreditMonthFlow
{
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;
    [JsonPropertyName("moneyIn")] public decimal MoneyIn { get; set; }
    [JsonPropertyName("moneyOut")] public decimal MoneyOut { get; set; }
}

/// <summary>Response of GET /reports/credit-statement/stats.</summary>
public class CreditStats
{
    [JsonPropertyName("toReceive")] public decimal ToReceive { get; set; }
    [JsonPropertyName("toPay")] public decimal ToPay { get; set; }
    [JsonPropertyName("net")] public decimal Net { get; set; }
    [JsonPropertyName("receivableAccounts")] public int ReceivableAccounts { get; set; }
    [JsonPropertyName("payableAccounts")] public int PayableAccounts { get; set; }
    [JsonPropertyName("overdueReceivable")] public decimal OverdueReceivable { get; set; }
    [JsonPropertyName("overduePayable")] public decimal OverduePayable { get; set; }
    [JsonPropertyName("oldestReceivableDays")] public int? OldestReceivableDays { get; set; }
    [JsonPropertyName("oldestPayableDays")] public int? OldestPayableDays { get; set; }
    [JsonPropertyName("collected")] public CreditMoneyPeriods Collected { get; set; } = new();
    [JsonPropertyName("paidOut")] public CreditMoneyPeriods PaidOut { get; set; } = new();
    [JsonPropertyName("byKind")] public List<CreditKindTotal> ByKind { get; set; } = new();
    [JsonPropertyName("ageing")] public CreditAgeing Ageing { get; set; } = new();
    [JsonPropertyName("topReceivable")] public List<CreditTopAccount> TopReceivable { get; set; } = new();
    [JsonPropertyName("topPayable")] public List<CreditTopAccount> TopPayable { get; set; } = new();
    [JsonPropertyName("monthly")] public List<CreditMonthFlow> Monthly { get; set; } = new();
}
