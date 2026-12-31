namespace POS.Client.Constants;

/// <summary>Money history of the staff (GET staff/money): kinds and their words.</summary>
public static class StaffMoneyConstants
{
    public const string Endpoint = "staff/money";

    public const string SalaryPaid = "salary_paid";
    public const string AdvanceGiven = "advance_given";
    public const string AdvanceReturned = "advance_returned";
    public const string AdvanceCut = "advance_cut";
    public const string Bonus = "bonus";
    public const string Goods = "goods";

    public const string DirectionOut = "out";
    public const string DirectionIn = "in";
    /// <summary>An opening advance: no money moved, so it is left out of the totals.</summary>
    public const string MethodOpening = "opening";

    public static readonly IReadOnlyList<(string Kind, string Label)> Kinds = new[]
    {
        (SalaryPaid, "Salary paid"),
        (AdvanceGiven, "Advance given"),
        (AdvanceReturned, "Advance returned"),
        (AdvanceCut, "Advance cut from salary"),
        (Bonus, "Bonus"),
        (Goods, "Goods taken"),
    };

    public static string KindLabel(string kind) =>
        Kinds.FirstOrDefault(k => k.Kind == kind).Label ?? kind;

    public static string MethodLabel(string method) => method switch
    {
        MethodOpening => "Opening balance",
        "salary" => "From salary",
        "exchange" or "goods" => "Goods",
        "" => string.Empty,
        _ => StaffEnums.PayModeLabel(method),
    };

    /// <summary>A person's history starts here: "everything" for the server's date filter.</summary>
    public static readonly DateTime HistoryStart = new(2020, 1, 1);

    /// <summary>Rows asked per page of a person's history, and when the whole period is needed.</summary>
    public const int PersonPageSize = 20;
    public const int FullPageSize = 100;

    /// <summary>Staff listed in the person filter.</summary>
    public const int PersonPickerSize = 100;
}
