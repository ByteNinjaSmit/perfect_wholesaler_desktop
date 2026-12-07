namespace POS.Client.Helpers;

/// <summary>
/// The "does the drawer tally?" rule used when a cash session is closed. Compared in whole
/// paise, like the server, so sub-paise noise never blocks or allows a close.
/// </summary>
public static class CashTally
{
    private const int PaisePerRupee = 100;

    public static long ToPaise(decimal rupees) =>
        (long)Math.Round(rupees * PaisePerRupee, MidpointRounding.AwayFromZero);

    public static bool IsTallied(decimal counted, decimal expected) => ToPaise(counted) == ToPaise(expected);

    /// <summary>"Tallied ✓", "Short ₹50.00" or "Excess ₹50.00" for counted − expected.</summary>
    public static string Describe(decimal difference)
    {
        var paise = ToPaise(difference);
        if (paise == 0) return "Tallied ✓";
        var amount = Math.Abs((decimal)paise / PaisePerRupee);
        return $"{(paise < 0 ? "Short" : "Excess")} ₹{amount:N2}";
    }
}
