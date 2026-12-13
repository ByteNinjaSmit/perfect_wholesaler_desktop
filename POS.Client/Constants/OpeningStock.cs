namespace POS.Client.Constants;

/// <summary>Wire values and limits of the opening stock API (/opening-stock).</summary>
public static class OpeningStockConstants
{
    public const string LocationWarehouse = "warehouse";
    public const string LocationStore = "store";

    public const string StatusPosted = "posted";
    public const string StatusPartiallyReversed = "partially_reversed";
    public const string StatusCancelled = "cancelled";

    public const int MaxLines = 500;

    /// <summary>Date-only format of <c>asOfDate</c> (an India business day).</summary>
    public const string DateKeyFormat = "yyyy-MM-dd";

    public const int FinancialYearStartMonth = 4;

    public const string Title = "Opening Stock";

    public static string StatusLabel(string? status) => status switch
    {
        StatusPosted            => "Posted",
        StatusPartiallyReversed => "Partially Reversed",
        StatusCancelled         => "Cancelled",
        _                       => status ?? string.Empty,
    };
}
