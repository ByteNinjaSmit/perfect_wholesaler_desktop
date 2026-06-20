using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Reads a Mongo reference that may arrive as null, a bare id string, or a
/// populated object ({ _id, name }). Always yields a <see cref="PopulatedRef"/>.
/// Serialisation is intentionally not supported here — writes use explicit
/// request DTOs that send the id string, so the model never round-trips out.
/// </summary>
public class PopulatedRefConverter : JsonConverter<PopulatedRef?>
{
    public override PopulatedRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.String:
                return new PopulatedRef { Id = reader.GetString() ?? string.Empty };

            case JsonTokenType.StartObject:
            {
                var reff = new PopulatedRef();
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                if (root.TryGetProperty("_id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                    reff.Id = idEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String)
                    reff.Name = nameEl.GetString() ?? string.Empty;
                return reff;
            }

            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, PopulatedRef? value, JsonSerializerOptions options)
    {
        if (value is null || !value.HasValue) writer.WriteNullValue();
        else writer.WriteStringValue(value.Id);
    }
}
