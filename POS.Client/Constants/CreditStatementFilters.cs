namespace POS.Client.Constants;

/// <summary>A one-click filter: the detailed filters it stands for, so the user sees what it did.</summary>
public sealed record CreditQuickFilter(
    string Label,
    string Status = CreditStatementConstants.StatusOpen,
    string Age = CreditStatementFilters.AgeAll,
    decimal? MinAmount = null,
    int? IdleDays = null);

/// <summary>A date chip of the History tab.</summary>
public enum CreditDateChoice { Today, Yesterday, ThisWeek, ThisMonth, LastMonth, ThisYear }

/// <summary>Quick filters, detailed filter values and their wording.</summary>
public static class CreditStatementFilters
{
    // "age" query values: the age of the account's oldest open item.
    public const string AgeAll = "all";
    public const string AgeD30 = "d30";
    public const string AgeD60 = "d60";
    public const string AgeD90 = "d90";
    public const string AgeOver90 = "over90";
    public const string AgeOver30 = "over30";

    public const decimal LargeAmount = 10_000m;
    public const int IdleQuickDays = 30;
    public const int MinIdleDays = 1;
    public const int MaxIdleDays = 365;

    public static readonly IReadOnlyList<CreditQuickFilter> QuickFilters = new[]
    {
        new CreditQuickFilter("All open"),
        new CreditQuickFilter("Overdue 30+ days", Age: AgeOver30),
        new CreditQuickFilter("Overdue 90+ days", Age: AgeOver90),
        new CreditQuickFilter("10,000 and above", MinAmount: LargeAmount),
        new CreditQuickFilter("No payment in 30 days", IdleDays: IdleQuickDays),
        new CreditQuickFilter("Settled", Status: CreditStatementConstants.StatusSettled),
    };

    public static readonly IReadOnlyList<(string Value, string Label)> Ages = new[]
    {
        (AgeAll, "Any age"),
        (AgeD30, "0 - 30 days"),
        (AgeD60, "31 - 60 days"),
        (AgeD90, "61 - 90 days"),
        (AgeOver90, "Over 90 days"),
        (AgeOver30, "Over 30 days"),
    };

    public const string MethodAll = "all";

    public static readonly IReadOnlyList<(string Value, string Label)> Methods = new[]
    {
        (MethodAll, "Any method"),
        ("cash", "Cash"),
        ("bank", "Bank"),
        ("upi", "UPI"),
        ("card", "Card"),
        ("cheque", "Cheque"),
    };

    public static readonly IReadOnlyList<(CreditDateChoice Choice, string Label)> DateChoices = new[]
    {
        (CreditDateChoice.Today, "Today"),
        (CreditDateChoice.Yesterday, "Yesterday"),
        (CreditDateChoice.ThisWeek, "This week"),
        (CreditDateChoice.ThisMonth, "This month"),
        (CreditDateChoice.LastMonth, "Last month"),
        (CreditDateChoice.ThisYear, "This year"),
    };

    public const string MoreFilters = "More filters";
    public const string NoMatchEmpty = "No accounts match these filters";
    public const string AmountMessage = "Enter the amounts as numbers, for example 5000.";
    public const string AmountOrderMessage = "The minimum amount cannot be more than the maximum.";
    public const string IdleDaysMessage = "Enter the number of days from 1 to 365.";
}
