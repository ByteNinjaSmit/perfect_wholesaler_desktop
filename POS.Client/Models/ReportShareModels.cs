using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;

namespace POS.Client.Models;

/// <summary>Report filters sent to POST /reports/share (same names as the report GET endpoints).</summary>
public class ReportShareFilters
{
    [JsonPropertyName("scope")] public string? Scope { get; set; }
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("dateFrom")] public string? DateFrom { get; set; }
    [JsonPropertyName("dateTo")] public string? DateTo { get; set; }
    [JsonPropertyName("categoryId")] public string? CategoryId { get; set; }
    [JsonPropertyName("stockStatus")] public string? StockStatus { get; set; }
    [JsonPropertyName("search")] public string? Search { get; set; }
}

public class ReportShareRequest
{
    [JsonPropertyName("reportType")] public string ReportType { get; set; } = string.Empty;
    [JsonPropertyName("filters")] public ReportShareFilters Filters { get; set; } = new();
    [JsonPropertyName("recipientUserIds")] public List<string> RecipientUserIds { get; set; } = new();
}

/// <summary>Everything the share dialog needs from the report screen that opened it.</summary>
public class ReportShareContext
{
    public string ReportType { get; init; } = string.Empty;
    public string ReportName { get; init; } = string.Empty;
    public string PeriodLabel { get; init; } = string.Empty;
    public string ScopeLabel { get; init; } = string.Empty;
    public ReportShareFilters Filters { get; init; } = new();
    /// <summary>Sent as X-Financial-Year-Id.</summary>
    public string? FinancialYearId { get; init; }
}

/// <summary>One selectable recipient (GET /reports/share/recipients).</summary>
public partial class ShareRecipientOption : ObservableObject
{
    [JsonPropertyName("userId")] public string UserId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("maskedMobile")] public string MaskedMobile { get; set; } = string.Empty;
    /// <summary>Server pre-check: super admins + managers of the scope.</summary>
    [JsonPropertyName("isDefault")] public bool IsDefault { get; set; }

    [ObservableProperty]
    [property: JsonIgnore]
    private bool _isSelected;

    [JsonIgnore]
    public string KindLabel => Kind switch
    {
        ReportShareConstants.KindSuperAdmin => "Super Admin",
        ReportShareConstants.KindStore => "Store",
        ReportShareConstants.KindWarehouse => "Central",
        _ => Kind,
    };
}

public class ReportShareRecipientEcho
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("maskedMobile")] public string MaskedMobile { get; set; } = string.Empty;
}

public class ReportShareResult
{
    [JsonPropertyName("notificationId")] public string NotificationId { get; set; } = string.Empty;
    [JsonPropertyName("queued")] public int Queued { get; set; }
    [JsonPropertyName("recipients")] public List<ReportShareRecipientEcho> Recipients { get; set; } = new();
    [JsonPropertyName("dryRun")] public bool DryRun { get; set; }
}
