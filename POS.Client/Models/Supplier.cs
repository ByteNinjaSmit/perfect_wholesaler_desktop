using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class Supplier
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;
    public string EnglishName { get; set; } = string.Empty;
    public string MarathiName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Gstin { get; set; } = string.Empty;
    public string StateType { get; set; } = "Within State";
    public decimal PendingAmount { get; set; }
    public bool IsActive { get; set; } = true;
}
