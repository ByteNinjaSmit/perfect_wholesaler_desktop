using System.Text.Json;
using System.Text.Json.Serialization;

namespace POS.Client.Helpers;

/// <summary>
/// The API sends every timestamp as UTC ("...Z"). System.Text.Json hands those back as
/// <see cref="DateTimeKind.Utc"/> values, which WPF formats without any zone conversion,
/// so a bill made at 01:25 IST showed as 07:55 PM of the previous day. Converting to the
/// PC's local zone at read time makes every bound date / time display in local (IST)
/// time, and leaves existing <c>ToLocalTime()</c> calls as harmless no-ops.
/// </summary>
internal static class UtcToLocal
{
    public static DateTime Normalize(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
}

/// <summary>Non-nullable timestamp: UTC on the wire, local in memory.</summary>
public sealed class UtcToLocalDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        UtcToLocal.Normalize(reader.GetDateTime());

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

/// <summary>Nullable timestamp: UTC on the wire, local in memory.</summary>
public sealed class UtcToLocalNullableDateTimeConverter : JsonConverter<DateTime?>
{
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Null ? null : UtcToLocal.Normalize(reader.GetDateTime());

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(value.Value);
        else writer.WriteNullValue();
    }
}
