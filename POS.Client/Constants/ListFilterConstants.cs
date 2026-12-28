namespace POS.Client.Constants;

/// <summary>Shared behaviour of the filtered list screens.</summary>
public static class ListFilterConstants
{
    /// <summary>Pause in typing after which a search box runs the search.</summary>
    public static readonly TimeSpan SearchPause = TimeSpan.FromMilliseconds(400);

    /// <summary>Date format of the dateFrom / dateTo query values.</summary>
    public const string QueryDateFormat = "yyyy-MM-dd";

    public const string AllStoresLabel = "All Stores";
    public const string DateOrderMessage = "The From date is after the To date.";
}
