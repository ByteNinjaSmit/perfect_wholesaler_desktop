using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary><see cref="PurchaseInvoice"/> (GET /purchases/:id) → read-only <see cref="BillDetailDocument"/>.</summary>
public static class PurchaseBillDetailMapper
{
    private const string IntraStatePrefix = "within";   // "Within State" vs "Outside State"
    private const string CreditBillType   = "credit";

    public static BillDetailDocument From(PurchaseInvoice p)
    {
        ArgumentNullException.ThrowIfNull(p);

        var lines = p.Items.Select((it, i) => new BillDetailLine
        {
            No              = i + 1,
            Name            = ItemName(it.ProductName, i + 1),
            Qty             = it.Qty,
            FreeQty         = it.FreeQty,
            Unit            = it.Unit,
            Mrp             = it.Mrp,
            Rate            = it.RateWithGst,
            DiscountPercent = it.DiscountPercent,
            GstPercent      = it.GstPercent,
            Taxable         = it.TotalTaxable,
            Gst             = it.TotalAmount - it.TotalTaxable,
            Total           = it.TotalAmount,
        }).ToList();

        // Detail carries the combined GST; the state type says how it splits.
        decimal gst = p.GstAmount > 0 ? p.GstAmount : lines.Sum(l => l.Gst);
        bool interState = !string.IsNullOrWhiteSpace(p.StateType)
                         && !p.StateType.Trim().StartsWith(IntraStatePrefix, StringComparison.OrdinalIgnoreCase);
        var (cgst, sgst) = interState ? (0m, 0m) : SplitIntraState(gst);

        var fields = new List<BillDetailField>();
        AddField(fields, "GST type", p.StateType);
        AddField(fields, "Ref bill", Join(" / ", p.RefBillPerson, p.RefBillNo));

        bool isCredit = string.Equals(p.BillType, CreditBillType, StringComparison.OrdinalIgnoreCase);
        var payments = new List<BillDetailAmount>
        {
            new(isCredit ? "Credit (payable)" : TenderLabel("cash"), p.GrandTotal, IsEmphasis: isCredit),
        };

        return new BillDetailDocument
        {
            Title         = TitlePurchase,
            BillNo        = p.BillNo,
            BillDate      = p.BillDate,
            StatusLabel   = StatusLabel(p.Status),
            BillTypeLabel = isCredit ? "Credit" : "Cash",
            ScopeLabel    = p.StoreDisplayName,
            Party = new BillParty
            {
                Heading    = "Supplier",
                Name       = string.IsNullOrWhiteSpace(p.SupplierName) ? "—" : p.SupplierName,
                Mobile     = p.SupplierMobile,
                Address    = p.SupplierAddress,
                Gstin      = p.SupplierGstin,
                ExtraLines = string.IsNullOrWhiteSpace(p.SupplierMarathiName)
                    ? Array.Empty<string>() : new[] { p.SupplierMarathiName.Trim() },
            },
            HeaderFields = fields,
            Lines        = lines,
            Totals       = BuildTotals(
                taxable:    p.TaxableAmount,
                cgst:       cgst,
                sgst:       sgst,
                igst:       interState ? gst : 0,
                discount:   p.TotalDiscount,
                freight:    p.FreightCharges,
                roundOff:   p.RoundOff,
                grandTotal: p.GrandTotal),
            TaxSummary   = BuildTaxSummary(lines),
            Payments     = payments,
            GrandTotal   = p.GrandTotal,
        };
    }
}
