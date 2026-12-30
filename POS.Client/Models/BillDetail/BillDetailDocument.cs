namespace POS.Client.Models.BillDetail;

/// <summary>
/// Read-only presentation model for one saved bill (sale, purchase, franchise sale,
/// sale return, purchase return). Built by the per-bill-type mappers in
/// <c>Helpers/BillDetail</c> and rendered by <c>BillDetailWindow</c>. Pure data:
/// no editing, no commands. Every <c>HasX</c> flag hides an empty section.
/// </summary>
public sealed class BillDetailDocument
{
    public string Title         { get; init; } = string.Empty;
    public string BillNo        { get; init; } = string.Empty;
    public DateTime BillDate    { get; init; }
    public string StatusLabel   { get; init; } = string.Empty;
    public string BillTypeLabel { get; init; } = string.Empty;
    /// <summary>Store / warehouse / "Warehouse -> Store X".</summary>
    public string ScopeLabel    { get; init; } = string.Empty;

    public BillParty Party { get; init; } = new();

    /// <summary>Label/value pairs: ref bill, salesman, narration, original bill, reason…</summary>
    public IReadOnlyList<BillDetailField> HeaderFields { get; init; } = Array.Empty<BillDetailField>();

    public IReadOnlyList<BillDetailLine> Lines { get; init; } = Array.Empty<BillDetailLine>();

    /// <summary>Exchange items (sale return); empty otherwise.</summary>
    public IReadOnlyList<BillDetailLine> SecondaryLines { get; init; } = Array.Empty<BillDetailLine>();
    public string SecondaryLinesTitle { get; init; } = string.Empty;

    /// <summary>Taxable, CGST, SGST, IGST, discount, freight, round off, grand total.</summary>
    public IReadOnlyList<BillDetailAmount> Totals { get; init; } = Array.Empty<BillDetailAmount>();

    /// <summary>Per GST-rate rows (tax by rate, note carries the taxable base).</summary>
    public IReadOnlyList<BillDetailAmount> TaxSummary { get; init; } = Array.Empty<BillDetailAmount>();

    /// <summary>Cash / UPI / credit / paid / due — or the settlement rows of a return.</summary>
    public IReadOnlyList<BillDetailAmount> Payments { get; init; } = Array.Empty<BillDetailAmount>();

    public decimal GrandTotal { get; init; }

    public bool IsCancelled =>
        string.Equals(StatusLabel, "CANCELLED", StringComparison.OrdinalIgnoreCase);

    public string WindowTitle => $"{Title} {BillNo} — View (read only)";

    public bool HasScope          => !string.IsNullOrWhiteSpace(ScopeLabel);
    public bool HasBillTypeLabel  => !string.IsNullOrWhiteSpace(BillTypeLabel);
    public bool HasHeaderFields   => HeaderFields.Count > 0;
    public bool HasLines          => Lines.Count > 0;
    public bool HasSecondaryLines => SecondaryLines.Count > 0;
    public bool HasTaxSummary     => TaxSummary.Count > 0;
    public bool HasPayments       => Payments.Count > 0;
    public bool HasTotals         => Totals.Count > 0;
    public int  ItemCount         => Lines.Count;
    public decimal TotalQty       => Lines.Sum(l => l.Qty);
}

/// <summary>Customer / supplier / buyer store block of a bill.</summary>
public sealed class BillParty
{
    /// <summary>"Customer", "Supplier", "Buyer store".</summary>
    public string Heading { get; init; } = string.Empty;
    public string Name    { get; init; } = string.Empty;
    public string Mobile  { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Gstin   { get; init; } = string.Empty;
    /// <summary>Extra free lines (Marathi name, Aadhaar…).</summary>
    public IReadOnlyList<string> ExtraLines { get; init; } = Array.Empty<string>();

    public bool HasMobile  => !string.IsNullOrWhiteSpace(Mobile);
    public bool HasAddress => !string.IsNullOrWhiteSpace(Address);
    public bool HasGstin   => !string.IsNullOrWhiteSpace(Gstin);
    public bool HasExtra   => ExtraLines.Count > 0;
}

public sealed record BillDetailField(string Label, string Value);

/// <summary>One item row of the read-only grid.</summary>
public sealed class BillDetailLine
{
    public int     No              { get; init; }
    public string  Name            { get; init; } = string.Empty;
    /// <summary>Muted second line under the name (barcode, reason of a refund…); empty = not shown.</summary>
    public string  Note            { get; init; } = string.Empty;
    public decimal Qty             { get; init; }
    public decimal FreeQty         { get; init; }
    public string  Unit            { get; init; } = string.Empty;
    public decimal Mrp             { get; init; }
    public decimal Rate            { get; init; }
    public decimal DiscountPercent { get; init; }
    public decimal GstPercent      { get; init; }
    public decimal Taxable         { get; init; }
    public decimal Gst             { get; init; }
    public decimal Total           { get; init; }
}

/// <summary>
/// Which optional columns of the item grid have something to show: a column that is empty on every line
/// is left out, which gives the item name the room.
/// </summary>
public sealed record BillLineColumns(bool Free, bool Unit, bool Mrp, bool Discount, bool GstPercent, bool Taxable, bool Gst)
{
    public static BillLineColumns From(IReadOnlyList<BillDetailLine> lines) => new(
        Free:       lines.Any(l => l.FreeQty != 0),
        Unit:       lines.Any(l => !string.IsNullOrWhiteSpace(l.Unit)),
        Mrp:        lines.Any(l => l.Mrp != 0),
        Discount:   lines.Any(l => l.DiscountPercent != 0),
        GstPercent: lines.Any(l => l.GstPercent != 0),
        Taxable:    lines.Any(l => l.Taxable != 0),
        Gst:        lines.Any(l => l.Gst != 0));
}

/// <summary>
/// One label/amount row (totals, GST-by-rate, payments). <see cref="Note"/> is a
/// short qualifier shown next to the label (account name, taxable base…).
/// </summary>
public sealed record BillDetailAmount(string Label, decimal Amount, string Note = "", bool IsEmphasis = false)
{
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}
