using System.Globalization;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>The dateFrom / dateTo query values of a date range picker.</summary>
public static class QueryDate
{
    public static string? Format(DateTime? date) =>
        date?.ToString(ListFilterConstants.QueryDateFormat, CultureInfo.InvariantCulture);

    /// <summary>Throws when the range is the wrong way round, so the list shows why instead of nothing.</summary>
    public static (string? From, string? To) Range(DateTime? from, DateTime? to) =>
        from > to
            ? throw new InvalidOperationException(ListFilterConstants.DateOrderMessage)
            : (Format(from), Format(to));
}
