using System;
using System.Linq;
using System.Security.Cryptography;

namespace POS.Client.Helpers;

/// <summary>
/// Single source of truth for password rules in the desktop client.
///
/// Mirrors the server zod rule (user.validation.ts → passwordSchema):
/// 8–128 characters with at least one uppercase, one lowercase and one digit.
/// Kept as a pure helper (no UI, no state) so user creation, the super-admin
/// password reset and any future flow all validate identically instead of
/// re-implementing the rule.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    /// <summary>Human-readable rule text — shown next to password inputs.</summary>
    public const string RuleDescription =
        "At least 8 characters, with an uppercase letter, a lowercase letter and a digit.";

    public static bool HasMinLength(string? password) =>
        !string.IsNullOrEmpty(password) && password.Length >= MinLength && password.Length <= MaxLength;

    public static bool HasUpper(string? password) =>
        !string.IsNullOrEmpty(password) && password.Any(char.IsUpper);

    public static bool HasLower(string? password) =>
        !string.IsNullOrEmpty(password) && password.Any(char.IsLower);

    public static bool HasDigit(string? password) =>
        !string.IsNullOrEmpty(password) && password.Any(char.IsDigit);

    /// <summary>True when the password satisfies every server-side rule.</summary>
    public static bool IsValid(string? password) =>
        HasMinLength(password) && HasUpper(password) && HasLower(password) && HasDigit(password);

    /// <summary>
    /// Validation message for an invalid password, or null when it is valid.
    /// </summary>
    public static string? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password)) return "Password is required.";
        if (password.Length < MinLength) return $"Password must be at least {MinLength} characters.";
        if (password.Length > MaxLength) return $"Password must be at most {MaxLength} characters.";
        if (!HasUpper(password) || !HasLower(password) || !HasDigit(password))
            return "Password must contain an uppercase letter, a lowercase letter and a digit.";
        return null;
    }

    // Ambiguous glyphs (O/0, l/1/I) are excluded — these passwords get read out
    // over a phone or copied off a note before the user changes them.
    private const string Upper  = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower  = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";
    private const string Symbols = "@#$%&*?";

    /// <summary>
    /// Generate a cryptographically random password that always satisfies
    /// <see cref="IsValid"/>. Used by the "Generate" action on reset screens.
    /// </summary>
    public static string Generate(int length = 12)
    {
        if (length < MinLength) length = MinLength;
        if (length > MaxLength) length = MaxLength;

        var all = Upper + Lower + Digits + Symbols;

        // Guarantee one character from each required class, then fill the rest.
        var chars = new char[length];
        chars[0] = PickRandom(Upper);
        chars[1] = PickRandom(Lower);
        chars[2] = PickRandom(Digits);
        chars[3] = PickRandom(Symbols);
        for (var i = 4; i < length; i++) chars[i] = PickRandom(all);

        Shuffle(chars);
        return new string(chars);
    }

    private static char PickRandom(string pool) => pool[RandomNumberGenerator.GetInt32(pool.Length)];

    private static void Shuffle(char[] buffer)
    {
        for (var i = buffer.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (buffer[i], buffer[j]) = (buffer[j], buffer[i]);
        }
    }
}
