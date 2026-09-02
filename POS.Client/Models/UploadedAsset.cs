using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Result of POST /uploads/image.</summary>
public class UploadedAsset
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("contentType")]
    public string ContentType { get; set; } = string.Empty;
}
