using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>GET warehouse-sales/context — the one warehouse this business sells from, plus the next bill number.</summary>
public class WarehouseSaleContext
{
    [JsonPropertyName("warehouse")]
    public WarehouseSaleContextWarehouse? Warehouse { get; set; }

    // The server sends the next bill number as a JSON number; a plain string property made the whole
    // context call throw, which left the warehouse unresolved (empty Firm box).
    [JsonPropertyName("nextBillNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string NextBillNo { get; set; } = string.Empty;
}

public class WarehouseSaleContextWarehouse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
