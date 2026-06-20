using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Reusable address block. Matches the server's address sub-document
/// ({ state, city, pincode, fullAddress }) used by Business, Warehouse and Store.
/// </summary>
public class EntityAddress
{
    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("city")]
    public string City { get; set; } = string.Empty;

    [JsonPropertyName("pincode")]
    public string Pincode { get; set; } = string.Empty;

    [JsonPropertyName("fullAddress")]
    public string FullAddress { get; set; } = string.Empty;
}

/// <summary>
/// Reusable contact block ({ phone, email }) used by Warehouse and Store.
/// </summary>
public class EntityContact
{
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;
}
