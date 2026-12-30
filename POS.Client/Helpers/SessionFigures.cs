using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>One box of the figure strip; <see cref="Operator"/> is the sign drawn before it ("+", "−", "=").</summary>
public sealed record FigureItem(string Operator, string Label, string Value, string Color = SessionFigures.Ink)
{
    public bool HasOperator => Operator.Length > 0;
}

/// <summary>
/// The figures of one cash session as the strip shows them: Opening + Cash in − Cash out = Expected, then the book
/// balance (open) or the counted cash and the difference (closed). Null = not known, never written as zero.
/// </summary>
public sealed record SessionFigures(
    bool IsOpen, decimal? Opening, decimal? CashIn, decimal? CashOut, decimal? Expected,
    decimal? BookBalance = null, decimal? Counted = null, decimal? Difference = null)
{
    public const string Ink = "#1C3A5C";
    public const string Green = "#1B7A33";
    public const string Red = "#C62828";
    public const string Blue = "#1565C0";

    public const string OpeningLabel = "Opening";
    public const string CashInLabel = "Cash in";
    public const string CashOutLabel = "Cash out";
    public const string ExpectedNowLabel = "Expected now";
    public const string ExpectedLabel = "Expected";
    public const string BookBalanceLabel = "Book balance";
    public const string CountedLabel = "Counted";
    public const string DifferenceLabel = "Difference";

    public static SessionFigures FromTotals(FlowTotals totals, bool isOpen) => new(isOpen, totals.Opening,
        totals.CashIn, totals.CashOut, totals.Expected, totals.BookBalance, totals.Counted, totals.Difference);

    /// <summary>An open session from its preview (null when the preview could not be read).</summary>
    public static SessionFigures Open(CashSession session, SessionPreview? preview) => new(true,
        preview?.Session?.OpeningCash ?? session.OpeningCash,
        preview?.Movements?.TotalIn,
        preview?.Movements?.TotalOut,
        preview?.ExpectedClosingCash,
        preview?.LinkedAccount != null ? preview.BookBalance : null);

    /// <summary>A closed session from what is stored on it.</summary>
    public static SessionFigures Closed(CashSession session) => new(false,
        session.OpeningCash, session.CashInValue, session.CashOutValue, session.ExpectedValue,
        Counted: session.ActualClosingCash, Difference: session.Difference);

    public IReadOnlyList<FigureItem> Items()
    {
        var items = new List<FigureItem>
        {
            new(string.Empty, OpeningLabel, SessionMoney.Full(Opening)),
            new("+", CashInLabel, SessionMoney.Full(CashIn), Green),
            new("−", CashOutLabel, SessionMoney.Full(CashOut), Red),
            new("=", IsOpen ? ExpectedNowLabel : ExpectedLabel, SessionMoney.Full(Expected)),
        };
        if (IsOpen)
        {
            items.Add(new FigureItem(string.Empty, BookBalanceLabel, SessionMoney.Full(BookBalance)));
            return items;
        }

        items.Add(new FigureItem(string.Empty, CountedLabel, SessionMoney.Full(Counted)));
        items.Add(Difference is { } gap
            ? new FigureItem(string.Empty, DifferenceLabel, SessionMoney.Tally(gap), ColorOfGap(gap))
            : new FigureItem(string.Empty, DifferenceLabel, SessionMoney.NotAvailable));
        return items;
    }

    private static string ColorOfGap(decimal gap) =>
        CashTally.ToPaise(gap) switch { 0 => Green, > 0 => Blue, _ => Red };
}
