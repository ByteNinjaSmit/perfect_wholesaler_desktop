namespace POS.Client.Constants;

/// <summary>
/// A4 portrait page metrics shared by the desktop bill layouts (Sale Invoice, Sale Return,
/// Purchase, Purchase Return). Device-independent units at 96 DPI.
/// </summary>
public static class PrintLayout
{
    /// <summary>210 mm at 96 DPI (793.7, rounded to whole units for crisp edges).</summary>
    public const double A4WidthDip  = 794;

    /// <summary>297 mm at 96 DPI (1122.5, rounded to whole units).</summary>
    public const double A4HeightDip = 1123;

    /// <summary>
    /// The bill content was authored on A5 metrics. Scaling it by this factor lifts fonts and
    /// fixed columns to A4 reading size, while star-sized columns absorb the remaining width
    /// and the taller page gives room for more item rows.
    /// </summary>
    public const double A4ContentScale = 1.2;

    /// <summary>Box the company logo is fitted into at the top-left of an A4 header.</summary>
    public const double LogoMaxWidth  = 112;
    public const double LogoMaxHeight = 48;

    /// <summary>Preview window size for the A4 layouts (page scrolls inside).</summary>
    public const double A4PreviewWindowWidth  = 880;
    public const double A4PreviewWindowHeight = 900;
}
