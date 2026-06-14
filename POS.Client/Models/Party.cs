using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class PartyAddressLine
{
    public string State { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;
    public string FullAddress { get; set; } = string.Empty;
}

public class PartyAddress
{
    public PartyAddressLine Billing { get; set; } = new();
    public PartyAddressLine Shipping { get; set; } = new();
}

public class Party
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Auto-generated human-readable code (e.g. CUST-000001). Read-only.</summary>
    public string PartyCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>Primary role: "customer" or "supplier".</summary>
    public string Type { get; set; } = "customer";

    /// <summary>Multi-role tags: customer | supplier | expense_vendor.</summary>
    public List<string> Roles { get; set; } = new();

    public string Gstin { get; set; } = string.Empty;
    public string Pan { get; set; } = string.Empty;
    public PartyAddress Address { get; set; } = new();

    public decimal CreditLimit { get; set; }
    public decimal CreditPeriod { get; set; }
    public decimal OpeningBalance { get; set; }

    /// <summary>"to_collect" (receivable) or "to_pay" (payable).</summary>
    public string BalanceType { get; set; } = "to_collect";

    public bool IsActive { get; set; } = true;
}
