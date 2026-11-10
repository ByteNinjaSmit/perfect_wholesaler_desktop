using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Role with its permission matrix (GET/POST/PATCH /roles).</summary>
public class Role
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;

    // Reuses ModulePermission (defined in Auth.cs) — same { module, c,r,u,d } shape.
    [JsonPropertyName("permissions")]
    public List<ModulePermission> Permissions { get; set; } = new();

    [JsonPropertyName("isSystem")]
    public bool IsSystem { get; set; }

    [JsonIgnore]
    public string PermissionSummary
    {
        get
        {
            var granted = Permissions.Count(p => p.Read || p.Create || p.Update || p.Delete);
            return $"{granted} module(s)";
        }
    }
}
