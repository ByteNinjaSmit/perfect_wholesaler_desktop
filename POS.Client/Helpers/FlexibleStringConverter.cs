using System.Text.Json;
using System.Text.Json.Serialization;

namespace POS.Client.Helpers;

/// <summary>
/// Reads a JSON value as string whether the server sends it as a string,
/// number, or boolean. Backend emits some fields (e.g. billNo) as numbers;
/// default System.Text.Json throws on number→string. Writes back as string.
/// </summary>
public class FlexibleStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString() ?? string.Empty;
            case JsonTokenType.Number:
                return reader.TryGetInt64(out long l) ? l.ToString() : reader.GetDouble().ToString();
            case JsonTokenType.True:
                return "true";
            case JsonTokenType.False:
                return "false";
            case JsonTokenType.Null:
                return string.Empty;
            case JsonTokenType.StartObject:
                // Populated ref (e.g. storeId -> { _id, name }). Take _id if present.
                using (var doc = JsonDocument.ParseValue(ref reader))
                {
                    if (doc.RootElement.TryGetProperty("_id", out var id))
                        return id.GetString() ?? string.Empty;
                    return string.Empty;
                }
            case JsonTokenType.StartArray:
                reader.Skip();
                return string.Empty;
            default:
                return string.Empty;
        }
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}
