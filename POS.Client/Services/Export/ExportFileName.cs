using System.IO;
using System.Text;

namespace POS.Client.Services.Export;

/// <summary>Pure helpers for export file and worksheet names.</summary>
public static class ExportFileName
{
    public const int MaxSheetNameLength = 31;
    private const char Separator = '-';
    private static readonly char[] InvalidSheetChars = { '[', ']', ':', '*', '?', '/', '\\' };

    /// <summary>Strips path-invalid characters, turns spaces into dashes and collapses repeats.</summary>
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Trim())
        {
            if (invalid.Contains(c)) continue;
            var ch = char.IsWhiteSpace(c) ? Separator : c;
            if (ch == Separator && sb.Length > 0 && sb[^1] == Separator) continue;
            sb.Append(ch);
        }
        return sb.ToString().Trim(Separator);
    }

    /// <summary>{slug}_{scope}_{from}-{to}_{now:yyyyMMdd-HHmm}.{ext}; missing parts are skipped.</summary>
    public static string Build(string slug, string? scope, DateTime? from, DateTime? to, DateTime now, string extension)
    {
        var parts = new List<string> { Sanitize(slug) };
        var scopePart = Sanitize(scope);
        if (scopePart.Length > 0) parts.Add(scopePart);
        if (from.HasValue && to.HasValue) parts.Add($"{from.Value:yyyyMMdd}-{to.Value:yyyyMMdd}");
        parts.Add($"{now:yyyyMMdd-HHmm}");
        parts.RemoveAll(string.IsNullOrEmpty);
        return $"{string.Join('_', parts)}.{extension.TrimStart('.')}";
    }

    /// <summary>Excel sheet names: no []:*?/\ characters, at most 31 characters, never empty.</summary>
    public static string SanitizeSheetName(string? name)
    {
        var clean = new string((name ?? string.Empty).Where(c => !InvalidSheetChars.Contains(c)).ToArray()).Trim();
        if (clean.Length == 0) clean = "Sheet";
        return clean.Length > MaxSheetNameLength ? clean[..MaxSheetNameLength] : clean;
    }

    /// <summary>Makes a sheet name unique among <paramref name="taken"/> (case-insensitive), within 31 characters.</summary>
    public static string UniqueSheetName(string? name, ISet<string> taken)
    {
        var baseName = SanitizeSheetName(name);
        var candidate = baseName;
        for (var i = 2; !taken.Add(candidate); i++)
        {
            var suffix = $" ({i})";
            var keep = Math.Min(baseName.Length, MaxSheetNameLength - suffix.Length);
            candidate = baseName[..keep] + suffix;
        }
        return candidate;
    }
}
