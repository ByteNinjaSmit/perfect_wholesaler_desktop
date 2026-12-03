using System.Text;

namespace POS.Client.Helpers;

/// <summary>
/// Turns machine identifiers into readable sentence-case text:
/// <c>USER_ROLE_CHANGED</c> → "User role changed", <c>retailRate</c> → "Retail rate",
/// <c>payment-split</c> → "Payment split".
/// </summary>
public static class TextHumanizer
{
    public static string Humanize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var s = value.Trim();

        var sb = new StringBuilder(s.Length + 8);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c is '_' or '-' or '.' or ' ')
            {
                if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
                continue;
            }
            // camelCase boundary: lower/digit followed by upper ("retailRate" → "retail Rate").
            if (char.IsUpper(c) && i > 0 && (char.IsLower(s[i - 1]) || char.IsDigit(s[i - 1])) && sb.Length > 0 && sb[^1] != ' ')
                sb.Append(' ');
            sb.Append(char.ToLowerInvariant(c));
        }

        var text = sb.ToString().Trim();
        if (text.Length == 0) return string.Empty;
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
