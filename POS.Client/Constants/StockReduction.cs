namespace POS.Client.Constants;

/// <summary>Wire values and limits of the stock reduction API (/stock-reductions).</summary>
public static class StockReductionConstants
{
    public const string StatusPosted = "posted";
    public const string StatusCancelled = "cancelled";

    public const int MaxLines = 500;

    public const string Title = "Stock Reduction";

    public static string StatusLabel(string? status) => status switch
    {
        StatusPosted    => "Posted",
        StatusCancelled => "Cancelled",
        _               => status ?? string.Empty,
    };
}
