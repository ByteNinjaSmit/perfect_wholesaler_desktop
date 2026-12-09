using System.Text.RegularExpressions;

namespace POS.Client.Helpers;

/// <summary>
/// Single source of truth for Indian contact / tax identifier rules in the desktop
/// client. Mirrors the server's shared/validation/indian-formats.ts so a value the
/// desktop accepts is never rejected by the API. Every check treats a blank value as
/// valid — these fields are optional on every form.
/// </summary>
public static class IndianFormats
{
    /// <summary>Digits in a canonical Indian mobile (input MaxLength on forms).</summary>
    public const int MobileLength = 10;

    public const string MobileMessage = "Enter a valid 10-digit mobile number (starts with 6-9).";
    public const string GstinMessage  = "Enter a valid 15-character GSTIN (e.g. 27ABCDE1234F1Z5).";
    public const string PanMessage    = "Enter a valid 10-character PAN (e.g. ABCDE1234F).";

    // ── English person / business name (warehouse tax-invoice customers) — mirrors the server's
    // shared/validation/person-name.ts exactly. Latin script; digits and . & ' ( ) / - allowed.
    public const int EnglishNameMinLength = 2;
    public const int EnglishNameMaxLength = 100;
    public const int EnglishNameMinLetters = 2;
    public const string EnglishNameMessage =
        "Enter the customer name in English (letters, digits and . & ' ( ) / - only, 2 to 100 characters)";
    public const string WalkInNameMessage = "Enter the real customer name, not \"Walk-in\"";
    public const string RequiredMobileMessage = "Enter a valid 10-digit mobile number";

    public static readonly Regex EnglishNameRegex = new(@"^[A-Za-z][A-Za-z0-9 .&'()/-]*$", RegexOptions.Compiled);
    private static readonly Regex WalkInNameRegex = new(@"^walk[\s-]*in$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex MobileRegex = new(@"^[6-9]\d{9}$", RegexOptions.Compiled);
    private static readonly Regex GstinRegex  = new(@"^\d{2}[A-Z]{5}\d{4}[A-Z][1-9A-Z]Z[0-9A-Z]$", RegexOptions.Compiled);
    private static readonly Regex PanRegex    = new(@"^[A-Z]{5}\d{4}[A-Z]$", RegexOptions.Compiled);

    /// <summary>Drop separators and a +91 / 91 / 0 prefix: "+91 98765-43210" becomes "9876543210".</summary>
    public static string NormalizeMobile(string? value)
    {
        var compact = Regex.Replace(value ?? string.Empty, @"[\s-]", string.Empty);
        if (Regex.IsMatch(compact, @"^\+91\d{10}$")) return compact[3..];
        if (Regex.IsMatch(compact, @"^91\d{10}$")) return compact[2..];
        if (Regex.IsMatch(compact, @"^0\d{10}$")) return compact[1..];
        return compact;
    }

    /// <summary>Trim and collapse runs of whitespace to a single space (server <c>normalizePersonName</c>).</summary>
    public static string NormalizePersonName(string? value)
        => Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim();

    /// <summary>True for the "Walk-in" placeholder in any case / spacing ("walk in", "WALK-IN").</summary>
    public static bool IsWalkInName(string? value) => WalkInNameRegex.IsMatch(NormalizePersonName(value));

    /// <summary>First failure message for a customer name that must be a real English name, or null when valid.</summary>
    public static string? EnglishNameProblem(string? value)
    {
        var name = NormalizePersonName(value);
        if (name.Length < EnglishNameMinLength || name.Length > EnglishNameMaxLength) return EnglishNameMessage;
        if (!EnglishNameRegex.IsMatch(name)) return EnglishNameMessage;
        if (name.Count(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z') < EnglishNameMinLetters) return EnglishNameMessage;
        if (IsWalkInName(name)) return WalkInNameMessage;
        return null;
    }

    /// <summary>True for a non-blank, valid 10-digit mobile (after +91 / 91 / 0 prefix and separators are dropped).</summary>
    public static bool IsValidRequiredMobile(string? value) => MobileRegex.IsMatch(NormalizeMobile(value?.Trim()));

    public static bool IsValidMobile(string? value)
    {
        var v = NormalizeMobile(value);
        return v.Length == 0 || MobileRegex.IsMatch(v);
    }

    public static bool IsValidGstin(string? value)
    {
        var v = (value ?? string.Empty).Trim().ToUpperInvariant();
        return v.Length == 0 || GstinRegex.IsMatch(v);
    }

    public static bool IsValidPan(string? value)
    {
        var v = (value ?? string.Empty).Trim().ToUpperInvariant();
        return v.Length == 0 || PanRegex.IsMatch(v);
    }
}
