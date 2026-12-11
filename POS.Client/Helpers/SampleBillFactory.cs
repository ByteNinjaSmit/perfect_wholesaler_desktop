using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Dummy bills for Help ▸ Test Print. They go through the real print windows, so the
/// test shows the business's chosen template (thermal / A4), terms, signature and the
/// shop-online QR exactly as a real bill would. Clearly marked so nobody mistakes one
/// for a valid invoice. Nothing is saved to the server.
/// </summary>
public static class SampleBillFactory
{
    private const string SampleBillNo = "TEST-PRINT";
    private const string SampleBarcode = "TEST0001";
    private const string SampleCustomer = "TEST PRINT - SAMPLE BILL";
    private const string SampleMobile = "9999999999";
    private const string SampleNote = "Sample bill for printer testing only. Not a valid invoice.";
    private const decimal GstPercent = 5m;
    private const string SampleSupplier = "TEST PRINT - SAMPLE SUPPLIER";
    private const string SampleUnit = "Pcs";
    private const string SampleStateType = "Within State";
    /// <summary>Purchase cost as a share of the sample selling rate.</summary>
    private const decimal SampleCostShare = 0.6m;

    private static readonly (string Name, decimal Qty, decimal Rate, decimal Mrp)[] SampleLines =
    {
        ("Formal Shirt Slim Fit", 2, 999m, 1299m),
        ("Denim Jeans Stretch", 1, 1399m, 1799m),
        ("Round Neck T-Shirt", 3, 399m, 499m),
    };

    public static SalesPrintData SaleInvoice()
    {
        var items = SampleLines.Select((l, i) => Line(i + 1, l.Name, l.Qty, l.Rate, l.Mrp)).ToList();
        var total = items.Sum(i => i.TotalAmount);
        var taxable = items.Sum(i => i.TotalTaxable);
        var gst = total - taxable;
        var mrpTotal = items.Sum(i => i.TotalMrp);

        return new SalesPrintData
        {
            BillNo = SampleBillNo,
            BillDate = DateTime.Now,
            BillType = "invoice",
            CustomerName = SampleCustomer,
            CustomerMobile = SampleMobile,
            Items = items,
            TaxableAmount = taxable,
            Cgst = gst / 2,
            Sgst = gst / 2,
            MrpTotal = mrpTotal,
            MrpDiscount = mrpTotal - total,
            GrandTotal = total,
            ReceivedAmount = total,
            CashAmount = total,
            Narration = SampleNote,
        };
    }

    public static BarcodeLabelItem BarcodeLabel()
    {
        var (name, _, rate, mrp) = SampleLines[0];
        return new BarcodeLabelItem
        {
            Name = name, Barcode = SampleBarcode, PriceText = LabelPricePolicy.PriceText(rate),
            Quantity = 1, Mrp = mrp, RetailRate = rate, Unit = SampleUnit,
        };
    }

    public static SaleReturnPrintData SaleReturn()
    {
        var (name, _, rate, _) = SampleLines[^1];
        var taxable = Math.Round(rate * 100m / (100m + GstPercent), 2);
        var rows = new List<SaleReturnPrintRow>
        {
            new() { No = 1, ProductName = name, Unit = SampleUnit, Qty = 1, Rate = rate, Amount = rate,
                    Taxable = taxable, Gst = rate - taxable, GstPercent = GstPercent },
        };

        return new SaleReturnPrintData
        {
            ReturnNo = SampleBillNo,
            ReturnDate = DateTime.Now,
            OriginalBillNo = SampleBillNo,
            OriginalBillDate = DateTime.Now.ToString("dd/MM/yy"),
            CustomerName = SampleCustomer,
            CustomerMobile = SampleMobile,
            ReturnMode = "exchange",
            Reason = SampleNote,
            Items = rows,
            ReturnTotal = rate,
            SettlementAmount = rate,
            TotalQty = 1,
        };
    }

    public static PurchasePrintData Purchase()
    {
        var items = SampleLines.Select((l, i) => PurchaseLine(i + 1, l.Name, l.Qty, l.Rate, l.Mrp)).ToList();
        var total = items.Sum(i => i.TotalAmount);
        var taxable = items.Sum(i => i.TotalTaxable);
        return new PurchasePrintData
        {
            BillNo = SampleBillNo,
            BillDate = DateTime.Now,
            BillType = "credit",
            StateType = SampleStateType,
            SupplierName = SampleSupplier,
            SupplierMobile = SampleMobile,
            RefBillNo = SampleBillNo,
            Items = items,
            TaxableAmount = taxable,
            Sgst = (total - taxable) / 2,
            GrandTotal = total,
            TotalQty = items.Sum(i => i.Qty),
        };
    }

    public static PurchaseReturnPrintData PurchaseReturn()
    {
        var (name, _, rate, mrp) = SampleLines[0];
        var cost = Math.Round(rate * SampleCostShare, 2);
        var taxable = Math.Round(cost * 100m / (100m + GstPercent), 2);
        return new PurchaseReturnPrintData
        {
            ReturnNo = SampleBillNo,
            ReturnDate = DateTime.Now,
            OriginalBillNo = SampleBillNo,
            Reason = SampleNote,
            SupplierName = SampleSupplier,
            SupplierMobile = SampleMobile,
            Items = new List<PurchaseReturnPrintRow> { new() { No = 1, ProductName = name, Unit = SampleUnit, Qty = 1, Mrp = mrp, Rate = cost, Amount = cost,
                Taxable = taxable, Gst = cost - taxable, GstPercent = GstPercent } },
            TaxableAmount = taxable,
            Sgst = (cost - taxable) / 2,
            Cgst = (cost - taxable) / 2,
            GrandTotal = cost,
            TotalQty = 1,
        };
    }

    private static PurchaseInvoiceItem PurchaseLine(int no, string name, decimal qty, decimal saleRate, decimal mrp)
    {
        var rateWithGst = Math.Round(saleRate * SampleCostShare, 2);
        var taxableRate = Math.Round(rateWithGst * 100m / (100m + GstPercent), 2);
        return new PurchaseInvoiceItem
        {
            No = no, ProductName = name, Unit = SampleUnit, Qty = qty, Mrp = mrp,
            GrossRate = taxableRate, TaxableRate = taxableRate, GstPercent = GstPercent, RateWithGst = rateWithGst,
            RetailRate = saleRate, TotalTaxable = taxableRate * qty, TotalAmount = rateWithGst * qty,
        };
    }

    private static SaleInvoiceItem Line(int no, string name, decimal qty, decimal rate, decimal mrp)
    {
        var total = qty * rate;
        var taxable = Math.Round(total * 100m / (100m + GstPercent), 2);
        var gst = total - taxable;
        return new SaleInvoiceItem
        {
            No = no, ProductName = name, Unit = "Pcs", Qty = qty, Mrp = mrp, RateWithGst = rate,
            TaxableRate = Math.Round(rate * 100m / (100m + GstPercent), 2), GstPercent = GstPercent,
            TotalTaxable = taxable, GstAmount = gst, CgstAmount = gst / 2, SgstAmount = gst / 2,
            TotalAmount = total, TotalMrp = qty * mrp,
        };
    }
}
