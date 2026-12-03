using System.Text.RegularExpressions;

namespace POS.Client.Helpers;

/// <summary>
/// Rules for a customer that money is held against (store credit, or an exchange
/// difference left unpaid on account). Mobile is the identity, so both a real name
/// and a valid 10-digit Indian mobile are required. Mirrors the server's
/// <c>resolveCreditCustomer</c> checks so a value accepted here is never rejected there.
/// </summary>
public static class CreditCustomerRules
{
    public const string WalkInName = "Walk-in";

    private static readonly Regex MobileRegex = new(@"^[6-9]\d{9}$", RegexOptions.Compiled);
    private static readonly Regex WalkInRegex = new(@"^walk-?\s?in$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool IsWalkInName(string? name) => WalkInRegex.IsMatch((name ?? string.Empty).Trim());

    /// <summary>Bill name usable as a prefill: blank for walk-in bills.</summary>
    public static string PrefillName(string? name) => IsWalkInName(name) ? string.Empty : (name ?? string.Empty).Trim();

    public static bool IsValidMobile(string? mobile) => MobileRegex.IsMatch((mobile ?? string.Empty).Trim());

    public static bool IsValidName(string? name) => !string.IsNullOrWhiteSpace(name) && !IsWalkInName(name);
}
