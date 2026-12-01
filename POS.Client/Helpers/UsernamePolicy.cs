using System.Text.RegularExpressions;

namespace POS.Client.Helpers;

/// <summary>
/// Single source of truth for username rules in the desktop client.
///
/// Mirrors the server rule: the username is lower-cased, then must be 3–30
/// characters of letters, digits, dot, underscore or hyphen.
/// </summary>
public static class UsernamePolicy
{
    public const int MinLength = 3;
    public const int MaxLength = 30;

    private static readonly Regex Pattern =
        new($@"\A[a-z0-9._-]{{{MinLength},{MaxLength}}}\z", RegexOptions.CultureInvariant);

    /// <summary>The form the server stores: trimmed and lower-cased.</summary>
    public static string Normalize(string? username) =>
        (username ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Validation message for an invalid username, or null when it is valid.
    /// </summary>
    public static string? Validate(string? username)
    {
        var value = Normalize(username);
        if (value.Length == 0) return "Username is required.";
        return Pattern.IsMatch(value)
            ? null
            : $"Username must be {MinLength}-{MaxLength} characters: letters, digits, dot, underscore or hyphen (no spaces).";
    }
}
