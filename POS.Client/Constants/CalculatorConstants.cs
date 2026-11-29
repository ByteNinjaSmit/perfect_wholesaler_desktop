namespace POS.Client.Constants;

/// <summary>Constants of the Smart Calculator (general keypad + GST / margin helper).</summary>
public static class CalculatorConstants
{
    /// <summary>Common GST slabs offered as one-click presets (percent).</summary>
    public static readonly IReadOnlyList<decimal> GstRatePresets = new decimal[] { 0m, 5m, 12m, 18m, 28m };

    /// <summary>GST rate pre-filled when the helper opens.</summary>
    public const decimal DefaultGstRate = 18m;

    /// <summary>Highest percentage the GST helper accepts.</summary>
    public const decimal MaxGstRate = 100m;

    /// <summary>Most digits the keypad accepts in one number.</summary>
    public const int MaxEntryDigits = 16;

    /// <summary>Decimals kept on every money result (paise).</summary>
    public const int MoneyDecimals = 2;

    /// <summary>Decimals kept on percentage results.</summary>
    public const int PercentDecimals = 2;

    /// <summary>Culture used to group digits in results (lakh / crore grouping).</summary>
    public const string DisplayCultureName = "en-IN";

    /// <summary>Shown for a result that cannot be computed.</summary>
    public const string EmptyResult = "—";

    public const string Zero = "0";
    public const string DecimalSeparator = ".";
    public const string NegativePrefix = "-";

    /// <summary>Keypad operator glyphs.</summary>
    public const char AddSymbol = '+';
    public const char SubtractSymbol = '\u2212';
    public const char MultiplySymbol = '\u00D7';
    public const char DivideSymbol = '\u00F7';
}

/// <summary>User-facing messages of the Smart Calculator.</summary>
public static class CalculatorMessages
{
    public const string DivideByZero = "Cannot divide by 0";
    public const string Overflow = "Result too large";
    public const string InvalidNumber = "Enter a valid number";
    public const string InvalidGstRate = "GST % must be between 0 and 100";
    public const string InvalidMarginPercent = "Margin % must be below 100";
    public const string NegativeCost = "Cost price cannot be negative";
    public const string SellingZero = "Selling price is 0 - margin % is undefined";
    public const string CostZero = "Cost price is 0 - markup % is undefined";
}
