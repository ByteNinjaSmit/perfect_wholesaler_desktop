using System.Globalization;
using POS.Client.Services.Export;

namespace POS.Client.Helpers;

/// <summary>Figures of report cells and tiles, with Indian grouping.</summary>
public static class Figure
{
    /// <summary>No rupee sign: the column header carries it. Paise only when there are some.</summary>
    public static string Money(decimal value) =>
        value.ToString(CashTally.ToPaise(value) % 100 == 0 ? "N0" : "N2", ExportFormatting.Indian);

    public static string Quantity(decimal value) =>
        value.ToString("#,##,##0.##", ExportFormatting.Indian);

    public static string Number(decimal value, int decimals) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), ExportFormatting.Indian);
}
