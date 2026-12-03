using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>
/// Renders audit-log before/after values and metadata as readable text (pure).
/// Rules, in order:
///   • null / empty                    → "—"
///   • JSON object with a display name  → that name (+ " (refNo)" when present)
///   • other JSON objects               → indented "Key: value" lines (depth 3)
///   • JSON arrays                      → one "• item" per line
///   • legacy util.inspect text (<c>new ObjectId('…')</c>) → its name, else "…" + last 6 hex
///   • bare 24-hex ObjectId             → "…" + last 6 hex
///   • ISO date-time                    → local "dd-MM-yyyy hh:mm tt"
///   • true / false                     → Yes / No; numbers as is
/// </summary>
public static class AuditValueFormatter
{
    public const string EmptyText = "—";
    public const string Bullet = "• ";
    public const string DateTimeFormat = "dd-MM-yyyy hh:mm tt";

    private const int MaxDepth = 3;
    private const int ShortIdLength = 6;
    private const string Ellipsis = "…";
    private const string Indent = "  ";
    private const string LegacyObjectIdMarker = "ObjectId(";

    /// <summary>Object properties that name a referenced record, in priority order.</summary>
    private static readonly string[] DisplayNameKeys = { "name", "label", "billNo", "username" };
    private const string RefNoKey = "refNo";
    private static readonly HashSet<string> IdKeys = new(StringComparer.Ordinal) { "_id", "id" };
    private static readonly HashSet<string> HiddenKeys = new(StringComparer.Ordinal) { "__v" };

    private static readonly Regex ObjectIdRegex = new("^[0-9a-fA-F]{24}$", RegexOptions.Compiled);
    private static readonly Regex LegacyNameRegex = new(@"\bname:\s*'([^']*)'", RegexOptions.Compiled);
    private static readonly Regex LegacyIdRegex = new(@"ObjectId\(\s*'([0-9a-fA-F]{24})'\s*\)", RegexOptions.Compiled);
    private static readonly Regex IsoDateTimeRegex = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}", RegexOptions.Compiled);

    // ── Public API ─────────────────────────────────────────────

    /// <summary>Readable text for one audit value (may span several lines).</summary>
    public static string Format(object? value) => value switch
    {
        null => EmptyText,
        JsonElement el => FormatElement(el, 0),
        string s => FormatString(s, 0),
        bool b => YesNo(b),
        DateTime dt => dt.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => FormatElement(JsonSerializer.SerializeToElement(value), 0),
    };

    /// <summary>The unformatted value (for tooltips): the raw string or the raw JSON text.</summary>
    public static string Raw(object? value) => value switch
    {
        null => EmptyText,
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => EmptyText,
        JsonElement { ValueKind: JsonValueKind.String } el => el.GetString() ?? EmptyText,
        JsonElement el => el.GetRawText(),
        string s => string.IsNullOrWhiteSpace(s) ? EmptyText : s,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? EmptyText,
    };

    /// <summary>Metadata as (humanized key, readable value) rows.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> FormatMeta(IReadOnlyDictionary<string, object>? meta)
    {
        if (meta == null || meta.Count == 0) return Array.Empty<KeyValuePair<string, string>>();
        return meta
            .Where(kv => !HiddenKeys.Contains(kv.Key))
            .Select(kv => new KeyValuePair<string, string>(AuditFieldLabels.For(kv.Key), Format(kv.Value)))
            .ToList();
    }

    /// <summary>"…" + the last 6 characters of an id.</summary>
    public static string ShortId(string id) =>
        id.Length <= ShortIdLength ? id : Ellipsis + id[^ShortIdLength..];

    // ── Elements ───────────────────────────────────────────────

    private static string FormatElement(JsonElement el, int depth) => el.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => EmptyText,
        JsonValueKind.String => FormatString(el.GetString(), depth),
        JsonValueKind.True => YesNo(true),
        JsonValueKind.False => YesNo(false),
        JsonValueKind.Number => el.GetRawText(),
        JsonValueKind.Object => FormatObject(el, depth),
        JsonValueKind.Array => FormatArray(el, depth),
        _ => el.GetRawText(),
    };

    private static string FormatObject(JsonElement obj, int depth)
    {
        if (TryRefText(obj, out var refText)) return refText;

        var props = obj.EnumerateObject().Where(p => !HiddenKeys.Contains(p.Name)).ToList();
        if (props.Count == 0) return EmptyText;
        if (depth >= MaxDepth) return "{" + Ellipsis + "}";

        var sb = new StringBuilder();
        foreach (var p in props)
        {
            var label = AuditFieldLabels.For(p.Name);
            var text = FormatElement(p.Value, depth + 1);
            if (sb.Length > 0) sb.Append('\n');
            if (text.Contains('\n'))
                sb.Append(label).Append(':').Append('\n').Append(IndentLines(text));
            else
                sb.Append(label).Append(": ").Append(text);
        }
        return sb.ToString();
    }

    private static string FormatArray(JsonElement arr, int depth)
    {
        var items = arr.EnumerateArray().ToList();
        if (items.Count == 0) return EmptyText;
        if (depth >= MaxDepth) return $"[{items.Count} item(s)]";

        var sb = new StringBuilder();
        foreach (var item in items)
        {
            var text = FormatElement(item, depth + 1);
            if (sb.Length > 0) sb.Append('\n');
            // Continuation lines of a multi-line item align under the bullet text.
            sb.Append(Bullet).Append(text.Replace("\n", "\n" + Indent));
        }
        return sb.ToString();
    }

    /// <summary>A referenced record: its display name (+ refNo), or a short id when it has only an id.</summary>
    private static bool TryRefText(JsonElement obj, out string text)
    {
        text = string.Empty;
        string? refNo = StringProp(obj, RefNoKey);

        foreach (var key in DisplayNameKeys)
        {
            var name = StringProp(obj, key);
            if (string.IsNullOrWhiteSpace(name)) continue;
            text = !string.IsNullOrWhiteSpace(refNo) && !string.Equals(refNo, name, StringComparison.Ordinal)
                ? $"{name} ({refNo})"
                : name;
            return true;
        }

        // { _id } / { id } only → short id.
        var props = obj.EnumerateObject().Where(p => !HiddenKeys.Contains(p.Name)).ToList();
        if (props.Count == 1 && IdKeys.Contains(props[0].Name) && props[0].Value.ValueKind == JsonValueKind.String)
        {
            var id = props[0].Value.GetString() ?? string.Empty;
            text = ObjectIdRegex.IsMatch(id) ? ShortId(id) : id;
            return text.Length > 0;
        }
        return false;
    }

    private static string? StringProp(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // ── Strings ────────────────────────────────────────────────

    private static string FormatString(string? s, int depth)
    {
        if (string.IsNullOrWhiteSpace(s)) return EmptyText;
        var t = s.Trim();

        // JSON stored as text (server sanitizeAuditValue stringifies objects).
        if ((t.StartsWith('{') && t.EndsWith('}')) || (t.StartsWith('[') && t.EndsWith(']')))
        {
            try
            {
                using var doc = JsonDocument.Parse(t);
                return FormatElement(doc.RootElement.Clone(), depth);
            }
            catch (JsonException) { /* not JSON: fall through (legacy inspect text, plain text) */ }
        }

        if (t.Contains(LegacyObjectIdMarker, StringComparison.Ordinal))
        {
            var name = LegacyNameRegex.Match(t);
            if (name.Success && !string.IsNullOrWhiteSpace(name.Groups[1].Value)) return name.Groups[1].Value;
            var id = LegacyIdRegex.Match(t);
            if (id.Success) return ShortId(id.Groups[1].Value);
        }

        if (ObjectIdRegex.IsMatch(t)) return ShortId(t);

        if (IsoDateTimeRegex.IsMatch(t) &&
            DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            return dto.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);

        if (bool.TryParse(t, out var b)) return YesNo(b);

        return s;
    }

    private static string YesNo(bool b) => b ? "Yes" : "No";

    private static string IndentLines(string text) =>
        Indent + text.Replace("\n", "\n" + Indent);
}
