using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>The period chips of the Party Statement: pure rules, the caller passes today (IST).</summary>
public static class StatementPeriods
{
    private const int FyStartMonth = 4;

    public static DateTime FinancialYearStart(DateTime today) =>
        new(today.Month >= FyStartMonth ? today.Year : today.Year - 1, FyStartMonth, 1);

    public static (DateTime From, DateTime To) Resolve(string period, DateTime today)
    {
        var day = today.Date;
        return period switch
        {
            PartyStatementConstants.PeriodThisMonth => Month(day, day),
            PartyStatementConstants.PeriodLastMonth => Month(day.AddMonths(-1), day),
            PartyStatementConstants.PeriodAll => (PartyStatementConstants.AllFrom, day),
            _ => (FinancialYearStart(day), day),
        };
    }

    private static (DateTime From, DateTime To) Month(DateTime anyDay, DateTime today)
    {
        var range = DateRangePresets.ForMonth(anyDay, today);
        return (range.From, range.To);
    }
}
