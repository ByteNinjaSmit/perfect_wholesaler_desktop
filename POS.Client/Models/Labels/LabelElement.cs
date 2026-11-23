using System.Text.Json.Serialization;

namespace POS.Client.Models.Labels;

/// <summary>
/// A single positioned element / field on a barcode label.
/// Coordinates and sizes are in absolute millimetres from the top-left of the sticker.
/// </summary>
public sealed class LabelElement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public LabelElementKind Kind { get; set; }
    public bool Visible { get; set; } = true;

    // ── Position & Dimensions (in mm) ────────────────────────────────────
    public double XMm { get; set; }
    public double YMm { get; set; }
    public double WidthMm { get; set; }
    public double HeightMm { get; set; }

    // ── Typography & Alignment ───────────────────────────────────────────
    public double FontSizePt { get; set; } = 8.0;
    public bool Bold { get; set; }
    public LabelAlignment Align { get; set; } = LabelAlignment.Left;
    public string? Prefix { get; set; }
    public int MaxLines { get; set; } = 1;
    public bool AutoShrink { get; set; } = true;

    // ── Barcode-specific options ─────────────────────────────────────────
    public BarcodeSymbology BarcodeFormat { get; set; } = BarcodeSymbology.Code128;
    public double? BarcodeHeightMm { get; set; }
    public bool ShowBarcodeText { get; set; } = false;

    // ── Free text (used when Kind == CustomText) ──────────────────────────
    public string? CustomText { get; set; }

    /// <summary>Creates an independent deep copy of this element.</summary>
    public LabelElement Clone() => new()
    {
        Id = Guid.NewGuid(),
        Kind = Kind,
        Visible = Visible,
        XMm = XMm,
        YMm = YMm,
        WidthMm = WidthMm,
        HeightMm = HeightMm,
        FontSizePt = FontSizePt,
        Bold = Bold,
        Align = Align,
        Prefix = Prefix,
        MaxLines = MaxLines,
        AutoShrink = AutoShrink,
        BarcodeFormat = BarcodeFormat,
        BarcodeHeightMm = BarcodeHeightMm,
        ShowBarcodeText = ShowBarcodeText,
        CustomText = CustomText
    };
}
