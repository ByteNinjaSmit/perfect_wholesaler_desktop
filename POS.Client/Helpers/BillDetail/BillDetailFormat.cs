using System.Globalization;
using POS.Client.Models.BillDetail;

namespace POS.Client.Helpers.BillDetail;

/// <summary>
/// Shared formatting for the bill-detail mappers: status / tender labels, the
/// non-zero amount rows and the GST-by-rate summary. Keeps every mapper consistent
/// and free of duplicated wording.
/// </summary>
public static class BillDetailFormat
{
    public const string TitleSale           = "Sale Invoice";
    public const string TitlePurchase       = "Purchase";
    public const string TitleFranchiseSale  = "Franchise Sale";
    public const string TitleSaleReturn     = "Sale Return";
    public const string TitleSaleRefund     = "Sale Refund";
    public const string TitlePurchaseReturn = "Purchase Return";

    public const string LabelTaxable    = "Taxable";
    public const string LabelCgst       = "CGST";
    public const string LabelSgst       = "SGST";
    public const string LabelIgst       = "IGST";
    public const string LabelGst        = "GST";
    public const string LabelDiscount   = "Discount";
    public const string LabelFreight    = "Freight";
    public const string LabelRoundOff   = "Round off";
    public const string LabelGrandTotal = "Grand total";
    public const string LabelPaid       = "Paid";
    public const string LabelDue        = "Due";

    private const decimal Epsilon = 0.005m;

    /// <summary>Upper-case status badge text ("CONFIRMED", "CANCELLED"…); "—" when empty.</summary>
    public static string StatusLabel(string? status) =>
        string.IsNullOrWhiteSpace(status) ? "—" : status.Trim().Replace('_', ' ').ToUpperInvariant();

    /// <summary>snake / lower text → sentence case: "collect_from_customer" → "Collect from customer".</summary>
    public static string Humanize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Trim().Replace('_', ' ').Replace('-', ' ');
        return char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..].ToLowerInvariant();
    }

    /// <summary>Payment method → display label (cash → Cash, upi → UPI…).</summary>
    public static string TenderLabel(string? method) => method?.Trim().ToLowerInvariant() switch
    {
        null or "" => string.Empty,
        "cash"     => "Cash",
        "upi"      => "UPI",
        "bank"     => "Bank",
        "card"     => "Card",
        "online"   => "Online",
        "credit"   => "Credit",
        "cheque"   => "Cheque",
        var other  => Humanize(other),
    };

    public static bool IsZero(decimal amount) => Math.Abs(amount) < Epsilon;

    /// <summary>Adds the row only when the amount is non-zero.</summary>
    public static void AddIfNonZero(ICollection<BillDetailAmount> rows, string label, decimal amount, string note = "")
    {
        if (!IsZero(amount)) rows.Add(new BillDetailAmount(label, amount, note));
    }

    /// <summary>Adds a label/value pair only when the value is present.</summary>
    public static void AddField(ICollection<BillDetailField> fields, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) fields.Add(new BillDetailField(label, value.Trim()));
    }

    /// <summary>Joins the non-empty parts with a separator.</summary>
    public static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    /// <summary>Total-row for the grand total (always shown, emphasised).</summary>
    public static BillDetailAmount GrandTotalRow(decimal amount, string label = LabelGrandTotal) =>
        new(label, amount, IsEmphasis: true);

    /// <summary>
    /// Standard totals block: taxable, CGST + SGST (or IGST), discount, freight,
    /// round off, grand total. Zero rows are skipped except taxable and grand total.
    /// </summary>
    public static List<BillDetailAmount> BuildTotals(
        decimal taxable, decimal cgst, decimal sgst, decimal igst,
        decimal discount, decimal freight, decimal roundOff, decimal grandTotal,
        string grandTotalLabel = LabelGrandTotal)
    {
        var rows = new List<BillDetailAmount> { new(LabelTaxable, taxable) };
        AddIfNonZero(rows, LabelCgst, cgst);
        AddIfNonZero(rows, LabelSgst, sgst);
        AddIfNonZero(rows, LabelIgst, igst);
        AddIfNonZero(rows, LabelDiscount, discount);
        AddIfNonZero(rows, LabelFreight, freight);
        AddIfNonZero(rows, LabelRoundOff, roundOff);
        rows.Add(GrandTotalRow(grandTotal, grandTotalLabel));
        return rows;
    }

    /// <summary>Splits a combined GST amount into equal CGST / SGST halves.</summary>
    public static (decimal cgst, decimal sgst) SplitIntraState(decimal gst)
    {
        decimal half = Math.Round(gst / 2m, 2);
        return (half, gst - half);
    }

    /// <summary>
    /// GST grouped by rate over the item lines: one row per rate ("GST 5%"), the
    /// amount is the tax, the note carries the taxable base. Zero-rated lines with no
    /// tax are skipped.
    /// </summary>
    public static List<BillDetailAmount> BuildTaxSummary(IEnumerable<BillDetailLine> lines) =>
        lines
            .GroupBy(l => l.GstPercent)
            .OrderBy(g => g.Key)
            .Select(g => new { Rate = g.Key, Taxable = g.Sum(l => l.Taxable), Gst = g.Sum(l => l.Gst) })
            .Where(g => !IsZero(g.Gst))
            .Select(g => new BillDetailAmount(
                $"{LabelGst} {g.Rate.ToString("0.##", CultureInfo.InvariantCulture)}%",
                g.Gst,
                $"on Rs. {g.Taxable.ToString("N2", CultureInfo.InvariantCulture)}"))
            .ToList();

    /// <summary>Item name with a numbered fallback when the server sends none.</summary>
    public static string ItemName(string? name, int no) =>
        string.IsNullOrWhiteSpace(name) ? $"Item {no}" : name.Trim();
}
