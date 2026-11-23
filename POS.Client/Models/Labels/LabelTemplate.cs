using System.Text.Json.Serialization;

namespace POS.Client.Models.Labels;

/// <summary>
/// A barcode label template specifying physical dimensions, sheet grid configuration,
/// and child field elements.
/// </summary>
public sealed class LabelTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    // ── Label Dimensions (in mm) ─────────────────────────────────────────
    public double WidthMm { get; set; } = 48.0;
    public double HeightMm { get; set; } = 20.0;

    // ── Grid Layout for Sheet printing ───────────────────────────────────
    public int Columns { get; set; } = 4;
    /// <summary>Rows per sheet (0 = automatic based on sheet height and gaps).</summary>
    public int Rows { get; set; } = 0;
    public double ColumnGapMm { get; set; } = 2.0;
    public double RowGapMm { get; set; } = 1.0;
    public LabelPageMargins PageMarginsMm { get; set; } = new(2.0, 0.0, 0.0, 2.0);

    // ── Printing & Appearance ────────────────────────────────────────────
    public LabelPaperKind PaperKind { get; set; } = LabelPaperKind.A4;
    public LabelOrientation Orientation { get; set; } = LabelOrientation.Portrait;
    public LabelBorderStyle BorderStyle { get; set; } = LabelBorderStyle.Hairline;

    // ── Child Elements ───────────────────────────────────────────────────
    public List<LabelElement> Elements { get; set; } = new();

    // ── Built-in & Default flags ─────────────────────────────────────────
    public bool IsBuiltIn { get; set; }
    public bool IsDefault { get; set; }

    /// <summary>Creates a clone of this template. If asNewCustom is true, generates a new ID and clears built-in status.</summary>
    public LabelTemplate Clone(bool asNewCustom = false) => new()
    {
        Id = asNewCustom ? Guid.NewGuid() : Id,
        Name = asNewCustom ? $"{Name} (Copy)" : Name,
        WidthMm = WidthMm,
        HeightMm = HeightMm,
        Columns = Columns,
        Rows = Rows,
        ColumnGapMm = ColumnGapMm,
        RowGapMm = RowGapMm,
        PageMarginsMm = new LabelPageMargins(PageMarginsMm.Top, PageMarginsMm.Left, PageMarginsMm.Right, PageMarginsMm.Bottom),
        PaperKind = PaperKind,
        Orientation = Orientation,
        BorderStyle = BorderStyle,
        Elements = Elements.Select(e => e.Clone()).ToList(),
        IsBuiltIn = asNewCustom ? false : IsBuiltIn,
        IsDefault = asNewCustom ? false : IsDefault
    };
}
