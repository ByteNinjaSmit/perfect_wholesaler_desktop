using System.Linq;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Maps a posted <see cref="SaleDetail"/> into the printable <see cref="SalesPrintData"/>.
/// Shared by the Sales screen (reprint) and the Sales List report so the receipt
/// layout stays consistent and the mapping lives in one place.
/// </summary>
public static class SaleReceiptBuilder
{
    private const string DefaultFirmName = "Perfect Wholesaler";

    public static SalesPrintData FromDetail(SaleDetail detail, string? firmName = null)
    {
        var s     = detail.Summary;
        var items = BuildItems(detail);
        // totalDiscountAmount is mrpDiscount + overallDiscountAmount (server) — split
        // back into its two steps for the print model. Only shown when the MRP
        // markdown is genuinely positive — a mix of MRP-tracked and untracked items
        // can otherwise leave this negative, which is not a discount to print.
        decimal overallDiscount = s?.OverallDiscountAmount ?? 0;
        decimal mrpDiscount     = (s?.TotalDiscountAmount ?? 0) - overallDiscount;
        var (cashPaid, bankPaid) = ResolveTenderSplit(detail);
        return new SalesPrintData
        {
            FirmName        = string.IsNullOrWhiteSpace(firmName) ? DefaultFirmName : firmName,
            BillNo          = detail.BillNo,
            BillDate        = detail.BillDate,
            BillType        = detail.BillType,
            CustomerName    = detail.Customer?.Name    ?? string.Empty,
            CustomerAddress = detail.Customer?.Address ?? string.Empty,
            CustomerMobile  = detail.Customer?.Mobile  ?? string.Empty,
            CustomerGstin   = detail.Customer?.Gstin   ?? string.Empty,
            Items           = items,
            TaxableAmount   = s?.TaxableAmount ?? 0,
            Cgst            = s?.CgstAmount ?? 0,
            Sgst            = s?.SgstAmount ?? 0,
            MrpTotal        = mrpDiscount > 0 ? items.Sum(i => i.TotalMrp) : 0,
            MrpDiscount     = mrpDiscount > 0 ? mrpDiscount : 0,
            TotalDiscount   = overallDiscount,
            FreightCharges  = detail.FreightCharges,
            RoundOff        = s?.RoundOff ?? 0,
            GrandTotal      = s == null ? 0 : (s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount),
            ReceivedAmount  = detail.PaidAmount,
            ReturnAmount    = detail.ReturnAmount,
            CashAmount      = cashPaid,
            BankAmount      = bankPaid,
            Narration       = detail.Narration,
            PaymentHistory  = SalePaymentHistory.Build(detail),
            BalanceDue      = detail.AmountDue,
        };
    }

    /// <summary>
    /// Split the amount received into its Cash and Bank/UPI parts for the
    /// receipt. Uses the persisted payment legs when present (multi-tender),
    /// otherwise routes the single paid amount by <see cref="SaleDetail.PaymentMethod"/>.
    /// Credit sales settle nothing at the counter → both zero.
    /// </summary>
    public static (decimal cash, decimal bank) ResolveTenderSplit(SaleDetail detail)
    {
        var legs = detail.PaymentSplits
            .Where(p => string.IsNullOrEmpty(p.Status)
                        || p.Status.Equals("completed", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (legs.Count > 0)
        {
            decimal cash = legs
                .Where(l => l.Method.Equals("cash", StringComparison.OrdinalIgnoreCase))
                .Sum(l => l.Amount);
            decimal bank = legs
                .Where(l => !l.Method.Equals("cash", StringComparison.OrdinalIgnoreCase)
                            && !l.Method.Equals("credit", StringComparison.OrdinalIgnoreCase))
                .Sum(l => l.Amount);
            return (cash, bank);
        }

        return detail.PaymentMethod?.ToLowerInvariant() switch
        {
            "credit" => (0m, 0m),
            "upi" or "bank" or "card" or "online" => (0m, detail.PaidAmount),
            _ => (detail.PaidAmount, 0m),
        };
    }

    public static List<SaleInvoiceItem> BuildItems(SaleDetail detail)
    {
        var list = new List<SaleInvoiceItem>();
        int no = 1;
        foreach (var it in detail.Items)
        {
            decimal gstAmt = it.GstAmount;
            list.Add(new SaleInvoiceItem
            {
                No                 = no++,
                ProductId          = it.ProductId,
                ProductName        = it.ProductName,
                Unit               = it.Unit,
                Qty                = it.Qty,
                FreeQty            = it.FreeQty,
                AvailableQty       = it.Qty,          // already sold; don't block display
                Mrp                = it.Mrp,
                DiscountPercent    = it.DiscountPercent,
                DiscountAmount     = it.DiscountAmount,
                TaxableRate        = it.Rate,
                GstPercent         = it.GstPercent,
                RateWithGst        = it.RetailRate,
                TotalTaxable       = it.TaxableAmount,
                TotalMrp           = Math.Round(it.Mrp * it.Qty, 2),
                TotalAmount        = it.TotalAmount,
                GstAmount          = gstAmt,
                CgstAmount         = Math.Round(gstAmt / 2m, 2),
                SgstAmount         = Math.Round(gstAmt / 2m, 2),
                MrpDiscountPercent = it.Mrp > 0
                    ? Math.Round((it.Mrp - it.RetailRate) / it.Mrp * 100m, 2) : 0,
                MrpDiscountAmount  = Math.Round((it.Mrp - it.RetailRate) * it.Qty, 2),
            });
        }
        return list;
    }
}
