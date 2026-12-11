using System.Globalization;
using POS.Client.Models.Printing;

namespace POS.Client.Helpers.Printing;

/// <summary>Number and word formats of the A4 bill (Indian digit grouping).</summary>
public static class A4BillFormat
{
    private static readonly NumberFormatInfo Indian = new()
    {
        NumberGroupSizes = new[] { 3, 2 },
        NumberGroupSeparator = ",",
        NumberDecimalSeparator = ".",
        NumberDecimalDigits = 2,
        NegativeSign = "-",
    };

    public static string Number(decimal value) => value.ToString("N2", Indian);

    public static string Rupees(decimal value) => $"₹{Number(value)}";

    /// <summary>"One Lakh ... Sixty Only" (the rupee sign is printed before it).</summary>
    public static string Words(decimal value) =>
        (value < 0 ? "Minus " : string.Empty) + AmountToWords.Convert(Math.Abs(value)).Replace(" Rupees", string.Empty);
}

/// <summary>The money breakup of a bill; <see cref="RoundOff"/> is derived so the printed lines add up to the total.</summary>
public sealed record A4Breakup(
    decimal SubTotal, decimal Discount, decimal Cgst, decimal Sgst, decimal Igst, decimal Freight, decimal RoundOff, decimal Total)
{
    /// <summary>Sub total less the bill discount.</summary>
    public decimal Net => SubTotal - Discount;
}

public static class A4BillMath
{
    private const decimal Paisa = 0.01m;
    private const decimal RoundOffTolerance = 1m;

    public const string DiscountOnSale = "Discount On Sale";
    public const string DiscountOnPurchase = "Discount On Purchase";
    public const string HalfGst = "HALF GST";

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Splits GST into two halves that add back to it exactly (the odd paisa goes to the second).</summary>
    public static (decimal Cgst, decimal Sgst) SplitGst(decimal gst)
    {
        var total = Money(gst);
        var first = Math.Floor(total * 100m / 2m) / 100m;
        return (first, total - first);
    }

    public static A4Breakup Breakup(IEnumerable<A4BillRow> rows, decimal discount, decimal cgst, decimal sgst,
        decimal igst, decimal freight, decimal total, decimal? storedRoundOff = null)
    {
        var subTotal = rows.Sum(r => r.Amount);
        decimal disc = Money(discount), c = Money(cgst), s = Money(sgst), i = Money(igst), f = Money(freight), t = Money(total);
        var roundOff = t - (subTotal - disc + c + s + i + f);
        if (storedRoundOff.HasValue && Math.Abs(roundOff - storedRoundOff.Value) > RoundOffTolerance)
            System.Diagnostics.Trace.TraceWarning($"A4 bill: derived round off {roundOff} differs from the stored {storedRoundOff} (total {t}).");
        return new A4Breakup(subTotal, disc, c, s, i, f, roundOff, t);
    }

    /// <summary>
    /// The lines between the items and the Total row. <paramref name="sameGstPercent"/> names the rate on the
    /// two GST lines; leave it null (mixed rates, estimates) for the plain label.
    /// </summary>
    public static IReadOnlyList<A4BillLine> Lines(A4Breakup b, decimal? sameGstPercent, string discountLabel = DiscountOnSale)
    {
        var lines = new List<A4BillLine> { new("Sub Total", b.SubTotal) };
        if (b.Discount != 0)
        {
            lines.Add(new A4BillLine(discountLabel, b.Discount, A4LineStyle.Paren));
            lines.Add(new A4BillLine(string.Empty, 0, A4LineStyle.Rule));
            lines.Add(new A4BillLine("Amount", b.Net));
        }
        if (b.Cgst != 0 || b.Sgst != 0)
        {
            string Rate(string tax) => sameGstPercent is > 0
                ? $"{HalfGst} ({tax} @{(sameGstPercent.Value / 2m).ToString("0.###", CultureInfo.InvariantCulture)}%)"
                : HalfGst;
            lines.Add(new A4BillLine(Rate("CGST"), b.Cgst));
            lines.Add(new A4BillLine(Rate("SGST"), b.Sgst));
        }
        if (b.Igst != 0) lines.Add(new A4BillLine("IGST", b.Igst));
        if (b.Freight != 0) lines.Add(new A4BillLine("Freight", b.Freight));
        if (b.RoundOff != 0) lines.Add(new A4BillLine("Round Off", b.RoundOff));
        return lines;
    }

    /// <summary>The GST rate shared by every line, or null when the lines differ.</summary>
    public static decimal? SameRate(IEnumerable<decimal> percents)
    {
        var distinct = percents.Distinct().Take(2).ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }

    /// <summary>
    /// Adds the party's previous and outstanding balance, only when the books' outstanding equals previous
    /// plus this bill's printed balance (minus it for a note that credits the account). Null otherwise: a
    /// pair that does not add up on paper, or disagrees with the ledger, is not printed.
    /// </summary>
    public static A4BillModel? WithBalance(A4BillModel model, decimal previous, decimal outstanding)
    {
        decimal before = Money(previous), after = Money(outstanding), change = after - before;
        var matches = Math.Abs(change - model.Balance) <= Paisa
                      || (model.IsReturn && Math.Abs(change + model.Balance) <= Paisa);
        return matches ? model with { PreviousBalance = before, Outstanding = after } : null;
    }
}
