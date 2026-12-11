using System.Linq;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>Builds the printable copy of a saved purchase (entry screen reprint and Purchase report).</summary>
public static class PurchasePrintFactory
{
    private const string DefaultFirmName = "Perfect Wholesaler";

    public static PurchasePrintData FromInvoice(PurchaseInvoice full) => new()
    {
        FirmName        = DefaultFirmName,
        DocumentId      = full.Id,
        BillNo          = full.BillNo,
        BillDate        = full.BillDate,
        BillType        = full.BillType,
        StateType       = full.StateType,
        SupplierName    = full.SupplierName,
        SupplierAddress = full.SupplierAddress,
        SupplierMobile  = full.SupplierMobile,
        SupplierGstin   = full.SupplierGstin,
        RefBillPerson   = full.RefBillPerson,
        RefBillNo       = full.RefBillNo,
        Items           = full.Items,
        TaxableAmount   = full.TaxableAmount,
        Sgst            = full.Sgst,
        Igst            = full.Igst,
        TotalDiscount   = full.TotalDiscount,
        // TotalDiscount also holds the line discounts, which are already inside the taxable amounts.
        BillDiscount    = full.LineDiscountAmount,
        FreightCharges  = full.FreightCharges,
        RoundOff        = full.RoundOff,
        GrandTotal      = full.GrandTotal,
        GstAmount       = full.GstAmount,
        TotalQty        = full.Items.Sum(i => i.Qty),
        PaidAtBilling   = full.PaymentLegs.Count > 0
            ? full.PaymentLegs.Where(l => l.Kind == FranchisePaymentLegKinds.AtBill).Sum(l => l.Amount)
            : full.PaidAmount,
    };
}
