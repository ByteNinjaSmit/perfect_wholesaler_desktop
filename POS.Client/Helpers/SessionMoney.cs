using POS.Client.Services.Export;

namespace POS.Client.Helpers;

/// <summary>
/// How the Cash Tally screens and the receive payment forms write money: ₹ with Indian grouping. A figure that could
/// not be read is written as <see cref="NotAvailable"/>, never as zero.
/// </summary>
public static class SessionMoney
{
    public const string NotAvailable = "Not available";
    public const string Blank = "—";
    public const string TalliedText = "Tallied";

    /// <summary>Always with paise: "₹ 1,23,456.50".</summary>
    public static string Full(decimal amount) => Write(amount, "N2");

    public static string Full(decimal? amount) => amount is { } value ? Full(value) : NotAvailable;

    /// <summary>For narrow columns: paise only when there are some ("₹ 1,250", "₹ 1,250.50").</summary>
    public static string Compact(decimal amount) => Write(amount, CashTally.ToPaise(amount) % 100 == 0 ? "N0" : "N2");

    public static string Compact(decimal? amount) => amount is { } value ? Compact(value) : NotAvailable;

    /// <summary>"Tallied", "Short ₹ 50" or "Excess ₹ 50.50" for counted − expected.</summary>
    public static string Tally(decimal difference)
    {
        var paise = CashTally.ToPaise(difference);
        if (paise == 0) return TalliedText;
        return $"{(paise < 0 ? "Short" : "Excess")} {Compact(Math.Abs(difference))}";
    }

    private static string Write(decimal amount, string format) =>
        (CashTally.ToPaise(amount) < 0 ? "-" : string.Empty)
        + "₹ " + Math.Abs(amount).ToString(format, ExportFormatting.Indian);
}
