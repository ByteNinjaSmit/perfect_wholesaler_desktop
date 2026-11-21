using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class Store
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;

    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("contact")]
    public EntityContact Contact { get; set; } = new();

    // Server populates managerId to { _id, name } on reads; writes send the id
    // string via StoreRequest, so this read-only ref never round-trips out.
    [JsonPropertyName("managerId")]
    public PopulatedRef? Manager { get; set; }

    [JsonPropertyName("storeType")]
    public string StoreType { get; set; } = "company";

    [JsonPropertyName("gstin")]
    public string Gstin { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsFranchise => string.Equals(StoreType, "franchise", StringComparison.OrdinalIgnoreCase);

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    // Public URL of this store's "Authorised Signatory" image (falls back to
    // the business-level signature on printed bills). Empty = not set.
    [JsonPropertyName("signature")]
    public string Signature { get; set; } = string.Empty;

    // Convenience for list display (City, State).
    [JsonIgnore]
    public string LocationLabel =>
        string.Join(", ",
            new[] { Address?.City, Address?.State }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
}
