using System.Globalization;
using POS.Client.Constants;

namespace POS.Client.Services.Calculator;

/// <summary>
/// Pure arithmetic of the Smart Calculator: keypad operations, GST split and margin / markup.
/// No UI, API or state - every method is deterministic and unit-testable. All "Try" methods
/// return false with a user-facing <c>error</c> instead of throwing.
/// </summary>
public static class CalculatorMath
{
    private const decimal Hundred = 100m;

    // ── Keypad arithmetic ───────────────────────────────────────────────────────

    /// <summary>Applies <paramref name="op"/> to both operands; fails on divide by zero or overflow.</summary>
    public static bool TryApply(decimal left, CalculatorOperator op, decimal right,
                                out decimal result, out string error)
    {
        result = 0m;
        error = string.Empty;
        try
        {
            switch (op)
            {
                case CalculatorOperator.Add: result = left + right; break;
                case CalculatorOperator.Subtract: result = left - right; break;
                case CalculatorOperator.Multiply: result = left * right; break;
                case CalculatorOperator.Divide:
                    if (right == 0m)
                    {
                        error = CalculatorMessages.DivideByZero;
                        return false;
                    }
                    result = left / right;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, null);
            }
            return true;
        }
        catch (OverflowException)
        {
            error = CalculatorMessages.Overflow;
            return false;
        }
    }

    /// <summary>
    /// The value the % key produces. With a pending + or - it is that percentage of the running
    /// total (200 + 10% adds 20); otherwise it is the entry divided by 100.
    /// </summary>
    public static decimal PercentValue(decimal entry, decimal? runningTotal, CalculatorOperator? pending)
        => runningTotal is { } total && pending is CalculatorOperator.Add or CalculatorOperator.Subtract
            ? total * entry / Hundred
            : entry / Hundred;

    /// <summary>The glyph shown for an operator.</summary>
    public static char Symbol(CalculatorOperator op) => op switch
    {
        CalculatorOperator.Add => CalculatorConstants.AddSymbol,
        CalculatorOperator.Subtract => CalculatorConstants.SubtractSymbol,
        CalculatorOperator.Multiply => CalculatorConstants.MultiplySymbol,
        CalculatorOperator.Divide => CalculatorConstants.DivideSymbol,
        _ => throw new ArgumentOutOfRangeException(nameof(op), op, null),
    };

    /// <summary>Maps a typed / printed character to an operator (ASCII and display glyphs).</summary>
    public static bool TryParseOperator(char c, out CalculatorOperator op)
    {
        switch (c)
        {
            case CalculatorConstants.AddSymbol:
                op = CalculatorOperator.Add; return true;
            case '-':
            case CalculatorConstants.SubtractSymbol:
                op = CalculatorOperator.Subtract; return true;
            case '*':
            case 'x':
            case 'X':
            case CalculatorConstants.MultiplySymbol:
                op = CalculatorOperator.Multiply; return true;
            case '/':
            case CalculatorConstants.DivideSymbol:
                op = CalculatorOperator.Divide; return true;
            default:
                op = default; return false;
        }
    }

    // ── Number text ─────────────────────────────────────────────────────────────

    /// <summary>Parses user text ("1,250.50", "-3", "5.") with the invariant culture.</summary>
    public static bool TryParseNumber(string? text, out decimal value)
        => decimal.TryParse(text?.Trim(),
                            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                            CultureInfo.InvariantCulture, out value);

    /// <summary>Plain, culture-neutral text of a number with no trailing zeros ("2.5", "-10").</summary>
    public static string FormatPlain(decimal value)
        => value.ToString("0.############################", CultureInfo.InvariantCulture);

    // ── GST ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Splits <paramref name="amount"/> into taxable value, GST and total. GST-inclusive amounts
    /// extract taxable = amount x 100 / (100 + rate); exclusive amounts add rate % on top. Money is
    /// rounded to paise; SGST takes the remainder so CGST + SGST always equals the GST amount.
    /// </summary>
    public static bool TryComputeGst(decimal amount, decimal ratePercent, bool amountIsInclusive,
                                     out GstBreakdown breakdown, out string error)
    {
        breakdown = new GstBreakdown(0m, 0m, 0m, 0m, 0m, 0m);
        error = string.Empty;

        if (ratePercent < 0m || ratePercent > CalculatorConstants.MaxGstRate)
        {
            error = CalculatorMessages.InvalidGstRate;
            return false;
        }

        try
        {
            decimal taxable, gst, total;
            if (amountIsInclusive)
            {
                total = amount;
                taxable = RoundMoney(amount * Hundred / (Hundred + ratePercent));
                gst = total - taxable;
            }
            else
            {
                taxable = amount;
                gst = RoundMoney(amount * ratePercent / Hundred);
                total = taxable + gst;
            }

            var cgst = RoundMoney(gst / 2m);
            breakdown = new GstBreakdown(taxable, gst, cgst, gst - cgst, gst, total);
            return true;
        }
        catch (OverflowException)
        {
            error = CalculatorMessages.Overflow;
            return false;
        }
    }

    // ── Margin / markup ─────────────────────────────────────────────────────────

    /// <summary>Derives profit, margin % and markup % from cost and selling price.</summary>
    public static MarginBreakdown MarginFromSellingPrice(decimal cost, decimal sellingPrice)
    {
        var profit = sellingPrice - cost;
        return new MarginBreakdown(
            cost,
            sellingPrice,
            profit,
            sellingPrice == 0m ? null : Math.Round(profit / sellingPrice * Hundred, CalculatorConstants.PercentDecimals),
            cost == 0m ? null : Math.Round(profit / cost * Hundred, CalculatorConstants.PercentDecimals));
    }

    /// <summary>
    /// Derives the selling price that yields <paramref name="marginPercent"/> (profit / selling)
    /// on <paramref name="cost"/>. A margin of 100 % or more has no finite selling price.
    /// </summary>
    public static bool TryMarginFromMarginPercent(decimal cost, decimal marginPercent,
                                                  out MarginBreakdown breakdown, out string error)
    {
        breakdown = new MarginBreakdown(cost, 0m, 0m, null, null);
        error = string.Empty;

        if (marginPercent >= Hundred)
        {
            error = CalculatorMessages.InvalidMarginPercent;
            return false;
        }

        try
        {
            var selling = RoundMoney(cost / (1m - marginPercent / Hundred));
            breakdown = MarginFromSellingPrice(cost, selling);
            return true;
        }
        catch (OverflowException)
        {
            error = CalculatorMessages.Overflow;
            return false;
        }
    }

    private static decimal RoundMoney(decimal value)
        => Math.Round(value, CalculatorConstants.MoneyDecimals, MidpointRounding.AwayFromZero);
}
