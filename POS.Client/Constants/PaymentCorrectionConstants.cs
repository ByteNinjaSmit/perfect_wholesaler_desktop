namespace POS.Client.Constants;

/// <summary>Fixed values of the Change Bill Payments screen. Wire values match the server (/payment-corrections).</summary>
public static class PaymentCorrectionConstants
{
    public const string NavKey = "PaymentCorrections";
    public const string ScreenTitle = "Change Bill Payments";

    /// <summary>Document direction: money we received / money we paid.</summary>
    public const string DirectionIn = "in";
    public const string DirectionOut = "out";

    /// <summary>Key of the group holding what was paid with the bill itself.</summary>
    public const string BillGroupKey = "bill";

    public const int ReasonMinLength = 3;
    public const int ReasonMaxLength = 300;

    /// <summary>Days shown by default, today included.</summary>
    public const int DefaultRangeDays = 7;

    public static readonly IReadOnlyList<string> ReasonChips = new[]
    {
        "Wrong payment mode", "Wrong account", "Split entered wrongly", "Customer paid later",
    };

    public static readonly IReadOnlyList<CashEnums.Option> TenderFilters = new CashEnums.Option[]
    {
        new() { Value = null, Label = "All" },
        new() { Value = "cash", Label = "Cash" },
        new() { Value = "online", Label = "UPI / Bank" },
        new() { Value = "credit", Label = "Credit" },
    };
}
