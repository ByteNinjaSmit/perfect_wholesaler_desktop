namespace POS.Client.Constants;

/// <summary>
/// Constants for the Barcode Label Designer and printing subsystem.
/// No magic numbers: dimensions, limits, scale ratios, and defaults live here.
/// </summary>
public static class LabelDesignerConstants
{
    /// <summary>1 mm in WPF device-independent pixels (96 DPI / 25.4 mm).</summary>
    public const double MmToPx = 3.7795275591;

    /// <summary>1 WPF DIP in millimetres.</summary>
    public const double PxToMm = 1.0 / MmToPx;

    // ── Label dimension limits ───────────────────────────────────────────
    public const double MinLabelWidthMm = 15.0;
    public const double MaxLabelWidthMm = 210.0;
    public const double MinLabelHeightMm = 10.0;
    public const double MaxLabelHeightMm = 297.0;

    public const int MinColumns = 1;
    public const int MaxColumns = 10;

    // ── Standard Sheet dimensions (A4) ───────────────────────────────────
    public const double A4WidthMm = 210.0;
    public const double A4HeightMm = 297.0;

    // ── Grid, spacing, and font defaults ────────────────────────────────
    public const double DefaultColumnGapMm = 2.0;
    public const double DefaultRowGapMm = 1.0;
    public const double DefaultPageMarginVerticalMm = 2.0;

    public const string DefaultFontFamily = "Segoe UI";
    public const double DefaultFontSizePt = 8.0;

    // ── Designer snapping and nudging ────────────────────────────────────
    public const double GridSnapMm = 0.5;
    public const double NudgeFineMm = 0.5;
    public const double NudgeCoarseMm = 2.0;

    // ── File storage and screen keys ─────────────────────────────────────
    public const string TemplatesFileName = "label-templates.json";
    public const string ScreenSinglePrint = "BarcodePrintWindow";
    public const string ScreenBulkPrint = "BulkBarcodeWindow";
}
