namespace POS.Client.Services.Calculator;

/// <summary>Four-function operators of the keypad.</summary>
public enum CalculatorOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
}

/// <summary>Which figure the user types in the margin helper (the other one is computed).</summary>
public enum MarginDriver
{
    SellingPrice,
    MarginPercent,
}

/// <summary>Outcome of a GST split. CGST + SGST always equals <see cref="GstAmount"/>.</summary>
public sealed record GstBreakdown(
    decimal Taxable,
    decimal GstAmount,
    decimal Cgst,
    decimal Sgst,
    decimal Igst,
    decimal Total);

/// <summary>
/// Outcome of a margin calculation. <see cref="MarginPercent"/> (profit / selling) and
/// <see cref="MarkupPercent"/> (profit / cost) are null when their divisor is zero.
/// </summary>
public sealed record MarginBreakdown(
    decimal Cost,
    decimal SellingPrice,
    decimal Profit,
    decimal? MarginPercent,
    decimal? MarkupPercent);
