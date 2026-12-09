using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ════════════════════════════════════════════════════════════════════════
// Warehouse "Customer Accounts" report — GET /warehouse-sales/accounts.
// Same shape as the franchise report (AccountGroupRow) but grouped by customer:
// groupId = customer mobile (or customer id), groupName = customer name.
// ════════════════════════════════════════════════════════════════════════

/// <summary>One customer row of the Warehouse Customer Accounts report.</summary>
public class WarehouseCustomerAccount : AccountGroupRow
{
    [JsonPropertyName("groupId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string GroupId { get; set; } = string.Empty;

    [JsonPropertyName("groupName")] public string GroupName { get; set; } = string.Empty;

    [JsonIgnore] public override string GroupKey => GroupId;

    /// <summary>The customer's name; falls back to the mobile / id key when the bills carry no name.</summary>
    [JsonIgnore] public override string DisplayName => string.IsNullOrWhiteSpace(GroupName) ? GroupId : GroupName;
}

/// <summary>Response of GET /warehouse-sales/accounts.</summary>
public class WarehouseAccountsReport
{
    [JsonPropertyName("totals")] public FranchiseAccountTotals Totals { get; set; } = new();
    [JsonPropertyName("groups")] public List<WarehouseCustomerAccount> Groups { get; set; } = new();
}
