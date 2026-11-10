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

    /// <summary>Auto-generated human-readable code (e.g. SUPP-000001). Read-only.</summary>
    public string PartyCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;
    public string Mobile { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>Party master is supplier-only.</summary>
    public string Type { get; set; } = "supplier";

    /// <summary>Multi-role tags: supplier | expense_vendor.</summary>
    public List<string> Roles { get; set; } = new();

    public string Gstin { get; set; } = string.Empty;
    public string Pan { get; set; } = string.Empty;
    public PartyAddress Address { get; set; } = new();

    public decimal CreditLimit { get; set; }
    public decimal CreditPeriod { get; set; }
    public decimal OpeningBalance { get; set; }

    /// <summary>"to_collect" (receivable) or "to_pay" (payable).</summary>
    public string BalanceType { get; set; } = "to_collect";

    /// <summary>
    /// Live ledger balance (invoices − payments − returns, signed). Read-only display
    /// value filled from GET /ledger/parties; the stored OpeningBalance stays the
    /// editable seed. Never sent back to the API.
    /// </summary>
    [JsonIgnore]
    public decimal LedgerBalance { get; set; }

    public bool IsActive { get; set; } = true;
}
