using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>GET warehouse-sales/context — the one warehouse this business sells from, plus the next bill number.</summary>
public class WarehouseSaleContext
{
    [JsonPropertyName("warehouse")]
    public WarehouseSaleContextWarehouse? Warehouse { get; set; }

    [JsonPropertyName("nextBillNo")]
    public string NextBillNo { get; set; } = string.Empty;
}

public class WarehouseSaleContextWarehouse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
