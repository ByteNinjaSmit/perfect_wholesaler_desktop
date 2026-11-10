using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Reads a store / warehouse reference that the API sends either populated
/// ({ _id, name }) on list rows or as a bare id string on create / update
/// responses. Without this, a successful create fails client-side with
/// "The JSON value could not be converted to NamedRef".
/// </summary>
public class NamedRefConverter : JsonConverter<NamedRef?>
{
    public override NamedRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.String:
                return new NamedRef { Id = reader.GetString() ?? string.Empty };

            case JsonTokenType.StartObject:
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                var named = new NamedRef();
                if (root.TryGetProperty("_id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                    named.Id = idEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String)
                    named.Name = nameEl.GetString() ?? string.Empty;
                return named;
            }

            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, NamedRef? value, JsonSerializerOptions options)
    {
        if (value is null) { writer.WriteNullValue(); return; }
        writer.WriteStartObject();
        writer.WriteString("_id", value.Id);
        writer.WriteString("name", value.Name);
        writer.WriteEndObject();
    }
}
