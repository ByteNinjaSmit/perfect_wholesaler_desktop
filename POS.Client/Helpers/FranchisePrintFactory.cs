using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Builds the two printable copies of a franchise sale from a saved <see cref="SaleDetail"/>:
///   • Sale invoice  — the WAREHOUSE copy (warehouse = seller, store = buyer/customer).
///   • Purchase invoice — the STORE copy (warehouse = supplier, store = buyer firm).
///
/// Centralised here so the Franchise Sale entry screen and the Franchise Sale List
/// report share one mapping instead of duplicating the line + summary math.
/// </summary>
public static class FranchisePrintFactory
{
    /// <summary>Map a saved franchise sale's line items into the shared invoice-row shape.</summary>
    public static List<SaleInvoiceItem> BuildItems(SaleDetail detail)
    {
        var list = new List<SaleInvoiceItem>();
        int no = 1;
        foreach (var it in detail.Items)
        {
            decimal gstAmt   = it.GstAmount;
            decimal netRate  = it.WholesaleRate > 0 ? it.WholesaleRate : it.RetailRate;
            list.Add(new SaleInvoiceItem
            {
                No                 = no++,
                ProductId          = it.ProductId,
                ProductName        = it.ProductName,
                Unit               = it.Unit,
                Qty                = it.Qty,
                FreeQty            = it.FreeQty,
                AvailableQty       = it.Qty,
                Mrp                = it.Mrp,
                DiscountPercent    = it.DiscountPercent,
                DiscountAmount     = it.DiscountAmount,
                TaxableRate        = it.Rate,
                GstPercent         = it.GstPercent,
                RateWithGst        = netRate,
                TotalTaxable       = it.TaxableAmount,
                TotalMrp           = Math.Round(it.Mrp * it.Qty, 2),
                TotalAmount        = it.TotalAmount,
                GstAmount          = gstAmt,
                CgstAmount         = Math.Round(gstAmt / 2m, 2),
                SgstAmount         = Math.Round(gstAmt / 2m, 2),
                MrpDiscountPercent = it.Mrp > 0 ? Math.Round((it.Mrp - netRate) / it.Mrp * 100m, 2) : 0,
                MrpDiscountAmount  = Math.Round((it.Mrp - netRate) * it.Qty, 2),
            });
        }
        return list;
    }

    /// <summary>Warehouse SALE copy — firm = warehouse, buyer = store (as "customer").</summary>
    public static SalesPrintData BuildSalePrint(SaleDetail detail, string warehouseName, string storeName)
    {
        var s = detail.Summary;
        var (cashPaid, bankPaid) = SaleReceiptBuilder.ResolveTenderSplit(detail);
        return new SalesPrintData
        {
            FirmName        = warehouseName,
            BillNo          = detail.BillNo,
            BillDate        = detail.BillDate,
            BillType        = detail.BillType,
            CustomerName    = storeName,
            CustomerAddress = string.Empty,
            CustomerMobile  = string.Empty,
            CustomerGstin   = string.Empty,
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
            CashAmount      = cashPaid,
            BankAmount      = bankPaid,
            Narration       = detail.Narration,
            Payments        = detail.PaymentHistory,
            DocumentId      = detail.Id,
            Salesperson     = detail.SalesmanName,
            PoNumber        = detail.RefBillNo,
            BillDiscount    = s?.OverallDiscountAmount ?? 0,
            PaidAtBilling   = SaleReceiptBuilder.PaidAtBilling(detail),
        };
    }

    /// <summary>Store PURCHASE copy — firm = store, supplier = warehouse.</summary>
    public static PurchasePrintData BuildPurchasePrint(SaleDetail detail, string warehouseName, string storeName)
    {
        var s     = detail.Summary;
        var items = BuildItems(detail);
        return new PurchasePrintData
        {
            FirmName      = storeName,
            BillNo        = detail.BillNo,
            BillDate      = detail.BillDate,
            BillType      = "Purchase (Franchise)",
            SupplierName  = warehouseName,
            RefBillPerson = detail.RefBillPerson,
            RefBillNo     = detail.RefBillNo,
            Items = items.Select(i => new PurchaseInvoiceItem
            {
                No              = i.No,
                ProductId       = i.ProductId,
                ProductName     = i.ProductName,
                Unit            = i.Unit,
                Qty             = i.Qty,
                FreeQty         = i.FreeQty,
                Mrp             = i.Mrp,
                GstPercent      = i.GstPercent,
                DiscountPercent = i.DiscountPercent,
                DiscountAmount  = i.DiscountAmount,
                TaxableRate     = i.TaxableRate,
                RateWithGst     = i.RateWithGst,
                WholesaleRate   = i.WholesaleRate,
                TotalTaxable    = i.TotalTaxable,
                TotalAmount     = i.TotalAmount,
            }).ToList(),
            TaxableAmount  = s?.TaxableAmount ?? 0,
            Sgst           = (s?.CgstAmount ?? 0) + (s?.SgstAmount ?? 0),
            TotalDiscount  = s?.TotalDiscountAmount ?? 0,
            FreightCharges = detail.FreightCharges,
            RoundOff       = s?.RoundOff ?? 0,
            GrandTotal     = s == null ? 0 : (s.GrandTotal > 0 ? s.GrandTotal : s.FinalAmount),
            TotalQty       = items.Sum(i => i.Qty),
            Payments       = detail.PaymentHistory,
            DocumentId     = detail.Id,
            BillDiscount   = s?.OverallDiscountAmount ?? 0,
            PaidAtBilling  = SaleReceiptBuilder.PaidAtBilling(detail),
            GstAmount      = (s?.CgstAmount ?? 0) + (s?.SgstAmount ?? 0),
        };
    }
}
