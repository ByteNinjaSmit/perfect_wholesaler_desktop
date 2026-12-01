using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Reads a Mongo user reference that may arrive as null, a bare id string
/// (unpopulated, e.g. "665…"), or a populated object ({ _id, name, username, email }).
/// Always yields a <see cref="UserRef"/>. Endpoints that don't populate
/// openedBy/closedBy (active/getById/preview) return the bare id — without this
/// the default object-only binding throws and the whole session fails to load.
/// </summary>
public class UserRefConverter : JsonConverter<UserRef?>
{
    public override UserRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;

            case JsonTokenType.String:
                return new UserRef { Id = reader.GetString() ?? string.Empty };

            case JsonTokenType.StartObject:
            {
                var u = new UserRef();
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                if (root.TryGetProperty("_id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                    u.Id = idEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String)
                    u.Name = nameEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("username", out var userEl) && userEl.ValueKind == JsonValueKind.String)
                    u.Username = userEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("email", out var emailEl) && emailEl.ValueKind == JsonValueKind.String)
                    u.Email = emailEl.GetString() ?? string.Empty;
                return u;
            }

            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, UserRef? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(value.Id);
    }
}
