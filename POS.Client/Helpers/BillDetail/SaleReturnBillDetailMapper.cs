using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary>
/// <see cref="SaleReturnDetail"/> (GET /returns/sales/:id) → read-only <see cref="BillDetailDocument"/>.
/// Returned items are the main lines, exchange items the secondary lines; the
/// settlement (refund / credit note / collect splits / left due) becomes the payment rows.
/// </summary>
public static class SaleReturnBillDetailMapper
{
    public const string WarehouseScopeLabel = "Warehouse";
    public const string ExchangeItemsTitle  = "Exchange items";
    public const string LabelPriceDifference = "Price difference";
    public const string LabelCollectedNow    = "Collected now";

    public static BillDetailDocument From(SaleReturnDetail d)
    {
        ArgumentNullException.ThrowIfNull(d);
        var lines    = BuildLines(d.Items);
        var exchange = BuildLines(d.ExchangeItems);
        var s        = d.Summary ?? new SaleSummaryNested();

        var fields = new List<BillDetailField>();
        AddField(fields, "Original bill", OriginalBillText(d));
        AddField(fields, "Reason", Join(" - ", ReasonText(d.ReasonCode), d.Reason));
        AddField(fields, "Disposition", SaleRefundEnums.DispositionLabel(d.DamageDisposition));

        var totals = BuildTotals(
            taxable:    s.TaxableAmount,
            cgst:       s.CgstAmount,
            sgst:       s.SgstAmount,
            igst:       0,
            discount:   s.OverallDiscountAmount,
            freight:    0,
            roundOff:   s.RoundOff,
            grandTotal: GrandTotalOf(s),
            grandTotalLabel: "Return total");
        if (d.HasExchange)
        {
            totals.Add(new BillDetailAmount("Exchange total", GrandTotalOf(d.ExchangeSummary ?? new SaleSummaryNested())));
            // Shown even at zero: it is what says the exchange was even.
            totals.Add(new BillDetailAmount(LabelPriceDifference, d.PriceDifference));
        }

        return new BillDetailDocument
        {
            Title               = TitleSaleReturn,
            BillNo              = d.ReferenceNumber,
            BillDate            = d.ReturnDate,
            StatusLabel         = StatusLabel(d.Status),
            BillTypeLabel       = Join(" · ", ModeText(d.ReturnMode), TypeText(d.ReturnType)),
            ScopeLabel          = d.Store?.HasValue == true ? d.Store.Name : WarehouseScopeLabel,
            Party = new BillParty
            {
                Heading = "Customer",
                Name    = string.IsNullOrWhiteSpace(d.Customer?.Name) ? "Walk-in" : d.Customer!.Name,
                Mobile  = d.Customer?.Mobile  ?? string.Empty,
                Address = d.Customer?.Address ?? string.Empty,
                Gstin   = d.Customer?.Gstin   ?? string.Empty,
            },
            HeaderFields        = fields,
            Lines               = lines,
            SecondaryLines      = exchange,
            SecondaryLinesTitle = exchange.Count > 0 ? ExchangeItemsTitle : string.Empty,
            Totals              = totals,
            TaxSummary          = BuildTaxSummary(lines),
            Payments            = BuildSettlement(d.Settlement),
            GrandTotal          = GrandTotalOf(s),
        };
    }

    private static decimal GrandTotalOf(SaleSummaryNested s) => s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount;

    // ── Plain words for the stored codes ──
    private static string ModeText(string? mode) =>
        string.IsNullOrWhiteSpace(mode) ? string.Empty : SaleReturnReportConstants.ModeLabel(mode);

    private static string TypeText(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "invoice"                => "Against invoice",
        "estimate" or "estimated" => "Against estimate",
        _                        => Humanize(type),
    };

    private static string ReasonText(string? code) =>
        SaleRefundEnums.ReasonOptions.FirstOrDefault(o => o.Value == code)?.Label ?? Humanize(code);

    private static string OriginalBillText(SaleReturnDetail d)
    {
        var o = d.OriginalSale;
        if (o == null) return d.BillNo > 0 ? d.BillNo.ToString() : string.Empty;
        var no = !string.IsNullOrWhiteSpace(o.ReferenceNumber) ? o.ReferenceNumber
               : o.BillNo > 0 ? o.BillNo.ToString() : string.Empty;
        return Join("  ", no, o.BillDate == default ? null : o.BillDate.ToString("dd-MM-yyyy"));
    }

    private static List<BillDetailLine> BuildLines(IEnumerable<SaleReturnDetailItem>? items) =>
        (items ?? Enumerable.Empty<SaleReturnDetailItem>()).Select((it, i) => new BillDetailLine
        {
            No              = i + 1,
            Name            = ItemName(it.ProductName, i + 1),
            Note            = string.IsNullOrWhiteSpace(it.Barcode) ? string.Empty : $"Barcode {it.Barcode.Trim()}",
            Qty             = it.Qty,
            Mrp             = it.Mrp,
            Rate            = it.UnitRate,
            DiscountPercent = it.DiscountPercent,
            GstPercent      = it.GstPercent,
            Taxable         = it.TaxableAmount,
            Gst             = it.GstAmount,
            Total           = it.TotalAmount,
        }).ToList();

    /// <summary>
    /// Settlement rows: the settlement itself (type · direction, account), then each
    /// collect split (Cash / UPI with its account), then any amount left due.
    /// </summary>
    internal static List<BillDetailAmount> BuildSettlement(SaleReturnSettlementInfo? st)
    {
        var rows = new List<BillDetailAmount>();
        if (st == null) return rows;

        string label = Join(" · ", Humanize(st.Type), Humanize(st.Direction));
        rows.Add(new BillDetailAmount(
            string.IsNullOrWhiteSpace(label) ? "Settlement" : label,
            st.Amount,
            Join(" · ", TenderLabel(st.RefundMode), st.Account?.Name),
            IsEmphasis: true));

        // One split is its own "collected" line; a single tender or several need the figure spelled out.
        if (st.ShowCollected && st.CollectSplits.Count != 1)
            AddIfNonZero(rows, LabelCollectedNow, st.Collected);

        foreach (var split in st.CollectSplits)
            AddIfNonZero(rows, TenderLabel(split.Method), split.Amount, split.Account?.Name ?? string.Empty);

        if (st.HasDue) rows.Add(new BillDetailAmount("Left due (udhaar)", st.Due, IsEmphasis: true));
        return rows;
    }
}
