using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

/// <summary>POST /roles/presets/apply body.</summary>
public class ApplyRolePresetsRequest
{
    [JsonPropertyName("keys")]
    public List<string> Keys { get; set; } = new();
}
