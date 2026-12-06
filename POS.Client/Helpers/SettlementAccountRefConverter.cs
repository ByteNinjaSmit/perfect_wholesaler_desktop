using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// A settlement's Cash &amp; Bank account arrives populated ({ _id, name, type, bankName, accountNumber })
/// on lists and as a bare id string on the create response; both shapes are accepted.
/// </summary>
public sealed class SettlementAccountRefConverter : JsonConverter<SettlementAccountRef?>
{
    public override SettlementAccountRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return new SettlementAccountRef { Id = reader.GetString() ?? string.Empty };
            case JsonTokenType.StartObject:
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                return new SettlementAccountRef
                {
                    Id = Text(root, "_id"),
                    Name = Text(root, "name"),
                    Type = Text(root, "type"),
                    BankName = Text(root, "bankName"),
                    AccountNumber = Text(root, "accountNumber"),
                };
            }
            case JsonTokenType.Null:
                return null;
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, SettlementAccountRef? value, JsonSerializerOptions options)
    {
        if (value == null) writer.WriteNullValue();
        else writer.WriteStringValue(value.Id);
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() ?? string.Empty : string.Empty;
}
