using System.Text.RegularExpressions;
using POS.Client.DTOs;

namespace POS.Client.Helpers;

/// <summary>
/// Turns the server's validation envelope ({ message, details: [{ field, message }] })
/// into one friendly line, replacing the bare "Validation failed" with the offending fields.
/// </summary>
public static class ApiErrorFormatter
{
    private const string GenericValidationMessage = "Validation failed";
    private static readonly string[] RequestPartPrefixes = { "body.", "query.", "params." };

    public static string Compose(string? message, IReadOnlyCollection<ApiFieldError>? details)
    {
        message = message?.Trim() ?? string.Empty;
        if (details is null || details.Count == 0) return message;

        var lines = details
            .Where(d => !string.IsNullOrWhiteSpace(d.Message))
            .Select(d => string.IsNullOrWhiteSpace(d.Field)
                ? d.Message!.Trim()
                : $"{Humanize(d.Field!)}: {d.Message!.Trim()}")
            .Distinct()
            .ToList();
        if (lines.Count == 0) return message;

        var fields = string.Join("; ", lines);
        var generic = message.Length == 0
            || message.StartsWith(GenericValidationMessage, StringComparison.OrdinalIgnoreCase);
        return generic ? fields : $"{message} — {fields}";
    }

    /// <summary>"body.staff.fullName" -> "Full name".</summary>
    public static string Humanize(string field)
    {
        foreach (var prefix in RequestPartPrefixes)
            if (field.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                field = field[prefix.Length..];

        var leaf = field.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? field;
        var spaced = Regex.Replace(leaf, "(?<=[a-z0-9])(?=[A-Z])", " ").Replace('_', ' ').Trim();
        return spaced.Length == 0 ? field : char.ToUpperInvariant(spaced[0]) + spaced[1..].ToLowerInvariant();
    }
}
