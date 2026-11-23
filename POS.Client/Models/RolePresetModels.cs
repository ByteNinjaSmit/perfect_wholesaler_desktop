using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// One entry of GET /roles/presets: the server-owned preset definition plus whether
/// this business already has a role for it.
/// </summary>
public class RolePresetInfo
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("permissions")]
    public List<ModulePermission> Permissions { get; set; } = new();

    /// <summary>True when the business already has a role for this preset (matched by key or name).</summary>
    [JsonPropertyName("created")]
    public bool Created { get; set; }

    /// <summary>Id of that existing role, or null.</summary>
    [JsonPropertyName("roleId")]
    public string? RoleId { get; set; }
}

/// <summary>A preset the apply call skipped (already present, or the name was taken).</summary>
public class SkippedRolePreset
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Data payload of POST /roles/presets/apply.</summary>
public class ApplyRolePresetsResult
{
    [JsonPropertyName("created")]
    public List<Role> Created { get; set; } = new();

    [JsonPropertyName("skipped")]
    public List<SkippedRolePreset> Skipped { get; set; } = new();
}
