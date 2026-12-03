using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// A system user (GET/POST/PATCH/DELETE /users). Named AppUser to avoid clashing
/// with the auth-layer UserInfo. roleId/storeId arrive populated ({ _id, name }).
/// </summary>
public class AppUser
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    // Optional contact detail — not used to sign in. May be "" or absent.
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    // Optional 10-digit mobile used for report delivery. May be "" or absent.
    [JsonPropertyName("mobile")]
    public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("roleId")]
    public PopulatedRef? Role { get; set; }

    [JsonPropertyName("storeId")]
    public PopulatedRef? Store { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    [JsonPropertyName("lastLoginAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? LastLoginAt { get; set; }

    [JsonIgnore]
    public string RoleName => Role?.Name ?? string.Empty;

    [JsonIgnore]
    public string StoreName => Store?.Name ?? "— Central —";
}
