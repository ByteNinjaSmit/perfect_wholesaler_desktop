using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary><see cref="PurchaseReturnDetail"/> (GET /returns/purchases/:id) → read-only <see cref="BillDetailDocument"/>.</summary>
public static class PurchaseReturnBillDetailMapper
{
    public static BillDetailDocument From(PurchaseReturnDetail d)
    {
        ArgumentNullException.ThrowIfNull(d);
        var s = d.Summary ?? new ReturnSummary();

        var lines = d.Items.Select((it, i) => new BillDetailLine
        {
            No              = i + 1,
            Name            = ItemName(it.Product?.Name, i + 1),
            Qty             = it.Qty,
            Unit            = it.Product?.Unit ?? string.Empty,
            Mrp             = it.Mrp,
            Rate            = it.RateWithGST,
            DiscountPercent = it.DiscountPercent,
            GstPercent      = it.GstPercent,
            Taxable         = it.TaxableAmount,
            Gst             = it.GstAmount,
            Total           = it.TotalAmount,
        }).ToList();

        var fields = new List<BillDetailField>();
        var o = d.OriginalPurchase;
        if (o != null)
            AddField(fields, "Original bill",
                Join("  ", o.ReferenceNumber, o.BillDate == default ? null : o.BillDate.ToString("dd-MM-yyyy")));
        AddField(fields, "Category", Humanize(d.ReturnCategory));
        AddField(fields, "Reason", Join(" - ", Humanize(d.ReasonCode), d.Reason));
        AddField(fields, "Notes", d.Notes);

        // The summary carries one GST figure — split it evenly, as the editor does.
        var (cgst, sgst) = SplitIntraState(s.GstAmount);

        var payments = new List<BillDetailAmount>();
        var st = d.Settlement;
        if (st != null)
        {
            payments.Add(new BillDetailAmount(
                string.IsNullOrWhiteSpace(st.Type) ? "Settlement" : Humanize(st.Type),
                st.Amount,
                Join(" · ", TenderLabel(st.RefundMode), st.Reference),
                IsEmphasis: true));
        }

        return new BillDetailDocument
        {
            Title         = TitlePurchaseReturn,
            BillNo        = d.ReferenceNumber,
            BillDate      = d.ReturnDate,
            StatusLabel   = StatusLabel(d.Status),
            BillTypeLabel = Humanize(d.ReturnType),
            Party = new BillParty
            {
                Heading = "Supplier",
                Name    = string.IsNullOrWhiteSpace(d.Supplier?.Name) ? "—" : d.Supplier!.Name,
                Mobile  = d.Supplier?.Mobile ?? string.Empty,
                Gstin   = d.Supplier?.Gstin  ?? string.Empty,
            },
            HeaderFields = fields,
            Lines        = lines,
            Totals       = BuildTotals(
                taxable:    s.TaxableAmount,
                cgst:       cgst,
                sgst:       sgst,
                igst:       0,
                discount:   s.DiscountAmount + s.OverallDiscountAmount,
                freight:    0,
                roundOff:   s.RoundOff,
                grandTotal: s.FinalAmount,
                grandTotalLabel: "Return total"),
            TaxSummary   = BuildTaxSummary(lines),
            Payments     = payments,
            GrandTotal   = s.FinalAmount,
        };
    }
}
