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
        var s = detail.Summary;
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
            Items           = BuildItems(detail),
            TaxableAmount   = s?.TaxableAmount ?? 0,
            Cgst            = s?.CgstAmount ?? 0,
            Sgst            = s?.SgstAmount ?? 0,
            TotalDiscount   = s?.TotalDiscountAmount ?? 0,
            FreightCharges  = detail.FreightCharges,
            RoundOff        = s?.RoundOff ?? 0,
            GrandTotal      = s == null ? 0 : (s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount),
            ReceivedAmount  = detail.PaidAmount,
            ReturnAmount    = detail.ReturnAmount,
            Narration       = detail.Narration,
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
