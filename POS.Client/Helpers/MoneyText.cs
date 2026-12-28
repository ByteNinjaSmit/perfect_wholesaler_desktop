using System.Globalization;

namespace POS.Client.Helpers;

/// <summary>Reading and writing the text of a money box. Money is decimal, rounded to 2 places.</summary>
public static class MoneyText
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static string Format(decimal value) => value.ToString("F2", CultureInfo.CurrentCulture);

    /// <summary>
    /// False when the text is not a usable amount (not a number, negative, or more than 2 decimals).
    /// <paramref name="amount"/> is the value to calculate with; an empty box is a valid 0.
    /// </summary>
    public static bool TryRead(string? text, out decimal amount)
    {
        amount = 0m;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return true;
        if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out var value) || value < 0m)
            return false;
        amount = Round(value);
        return amount == value;
    }
}
