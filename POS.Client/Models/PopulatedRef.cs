using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>
/// A Mongo reference that the API returns either as a bare id string
/// (e.g. "65f…") or as a populated object ({ _id, name }). The custom
/// converter normalises both shapes into Id (+ Name when available).
/// </summary>
[JsonConverter(typeof(PopulatedRefConverter))]
public class PopulatedRef
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public bool HasValue => !string.IsNullOrWhiteSpace(Id);
}
