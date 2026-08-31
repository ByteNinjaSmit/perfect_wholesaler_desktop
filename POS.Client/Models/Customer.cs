using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Sale-entry mobile auto-fill result — the most recent real customer captured
/// for a typed phone number (GET /sales/customer-lookup). Null when none on file.
/// </summary>
public class SaleCustomerLookup
{
    [JsonPropertyName("name")]    public string Name    { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string Mobile  { get; set; } = string.Empty;
    [JsonPropertyName("address")] public string Address { get; set; } = string.Empty;
    [JsonPropertyName("gstin")]   public string Gstin   { get; set; } = string.Empty;
}

public class Customer
{
    public int Id { get; set; }
    public string EnglishName { get; set; } = string.Empty;
    public string MarathiName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Aadhar { get; set; } = string.Empty;
    public string Gstin { get; set; } = string.Empty;
    public decimal PendingAmount { get; set; }
    public bool IsActive { get; set; } = true;
}
