using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary>
/// A refund without a bill (GET /returns/refunds/:id) → read-only <see cref="BillDetailDocument"/>.
/// Each line carries why the goods came back and where they went; the payout legs are the payment rows.
/// </summary>
public static class SaleRefundBillDetailMapper
{
    public const string NoBillLabel        = "No bill";
    public const string LabelNotes         = "Notes";
    public const string LabelMadeBy        = "Made by";
    public const string LabelTotalRefunded = "Total refunded";
    private const string WalkInName        = "Walk-in";

    public static BillDetailDocument From(SaleRefundRecord r)
    {
        ArgumentNullException.ThrowIfNull(r);

        var lines = r.Items.Select((it, i) => new BillDetailLine
        {
            No    = i + 1,
            Name  = ItemName(it.ProductName, i + 1),
            Note  = Join(" → ", SaleRefundEnums.ReasonLabel(it.ReasonCode), SaleRefundEnums.DispositionLabel(it.Disposition)),
            Qty   = it.Qty,
            Unit  = it.Unit,
            Rate  = it.Rate,
            Total = it.Amount,
        }).ToList();

        var fields = new List<BillDetailField>();
        AddField(fields, LabelNotes, r.Notes);
        AddField(fields, LabelMadeBy, r.CreatedBy?.Display);

        return new BillDetailDocument
        {
            Title         = TitleSaleRefund,
            BillNo        = r.ReferenceNumber,
            BillDate      = r.RefundDate,
            StatusLabel   = StatusLabel(r.Status),
            BillTypeLabel = NoBillLabel,
            ScopeLabel    = r.Store?.HasValue == true ? r.Store.Name : r.Warehouse?.Name ?? string.Empty,
            Party = new BillParty
            {
                Heading = "Customer",
                Name    = string.IsNullOrWhiteSpace(r.Customer.Name) ? WalkInName : r.Customer.Name,
                Mobile  = r.Customer.Mobile,
            },
            HeaderFields = fields,
            Lines        = lines,
            Totals       = new[] { GrandTotalRow(r.TotalAmount, LabelTotalRefunded) },
            Payments     = r.Payments
                .Select(p => new BillDetailAmount(TenderLabel(p.Method), p.Amount, p.Account?.Name ?? string.Empty))
                .ToList(),
            GrandTotal   = r.TotalAmount,
        };
    }
}
