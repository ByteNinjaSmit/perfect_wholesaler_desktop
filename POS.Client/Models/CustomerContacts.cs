using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>One distinct customer mobile in GET /reports/customer-contacts.</summary>
public class CustomerContactRow
{
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("lastSaleAt")] public DateTime? LastSaleAt { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }

    /// <summary>1-based position across all pages (the grid's # column); set by the view model.</summary>
    [JsonIgnore] public int RowNumber { get; set; }
}

/// <summary>One page of distinct customer mobiles (most recent sale first).</summary>
public class CustomerContactsResult
{
    [JsonPropertyName("rows")] public List<CustomerContactRow> Rows { get; set; } = new();
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;
}
