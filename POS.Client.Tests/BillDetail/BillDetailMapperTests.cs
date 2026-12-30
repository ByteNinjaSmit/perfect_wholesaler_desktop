using POS.Client.Helpers.BillDetail;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using Xunit;

namespace POS.Client.Tests.BillDetail;

public class BillDetailMapperTests
{
    private static SaleDetail Sale(string status = "confirmed", string billType = "invoice") => new()
    {
        Id = "s1", BillNo = "SI-0001", BillDate = new DateTime(2026, 12, 3, 10, 30, 0),
        Status = status, BillType = billType, PaymentMethod = "cash",
        PaidAmount = 1050m, PaymentStatus = "paid", FreightCharges = 0m,
        SalesmanCode = "S1", SalesmanName = "Ravi", Narration = "Diwali",
        CustomerMarathiName = "राम", CustomerAadhar = "1234",
        Customer = new SaleCustomerNested { Name = "Ram", Mobile = "9999999999", Address = "Pune", Gstin = "27ABC" },
        Summary = new SaleSummaryNested
        {
            GrandTotal = 1050m, TaxableAmount = 1000m, CgstAmount = 25m, SgstAmount = 25m, RoundOff = 0m,
        },
        PaymentSplits = new List<SalePaymentSplit>
        {
            new() { Method = "cash", Amount = 600m, Status = "completed" },
            new() { Method = "upi",  Amount = 450m, Status = "completed" },
        },
        Items = new List<SaleDetailItem>
        {
            new() { ProductName = "Shirt", Unit = "PCS", Qty = 2, Mrp = 600, Rate = 400, RetailRate = 420, GstPercent = 5,
                    TaxableAmount = 800, GstAmount = 40, TotalAmount = 840 },
            new() { ProductName = "",      Unit = "PCS", Qty = 1, Mrp = 250, Rate = 200, RetailRate = 210, GstPercent = 5,
                    TaxableAmount = 200, GstAmount = 10, TotalAmount = 210 },
        },
    };

    private static decimal Amount(IEnumerable<BillDetailAmount> rows, string label) =>
        rows.Single(r => r.Label == label).Amount;

    [Fact]
    public void Sale_MapsHeaderPartyLinesTotals()
    {
        var doc = SaleBillDetailMapper.From(Sale(), "Store A");

        Assert.Equal(BillDetailFormat.TitleSale, doc.Title);
        Assert.Equal("SI-0001", doc.BillNo);
        Assert.Equal("CONFIRMED", doc.StatusLabel);
        Assert.Equal("Store A", doc.ScopeLabel);
        Assert.Equal("Ram", doc.Party.Name);
        Assert.Contains("राम", doc.Party.ExtraLines);
        Assert.Equal(2, doc.Lines.Count);
        Assert.Equal("Item 2", doc.Lines[1].Name);          // numbered fallback
        Assert.Equal(420m, doc.Lines[0].Rate);              // rate incl GST
        Assert.Equal(1000m, Amount(doc.Totals, BillDetailFormat.LabelTaxable));
        Assert.Equal(25m, Amount(doc.Totals, BillDetailFormat.LabelCgst));
        Assert.Equal(1050m, doc.Totals.Last().Amount);
        Assert.True(doc.Totals.Last().IsEmphasis);
        Assert.DoesNotContain(doc.Totals, r => r.Label == BillDetailFormat.LabelFreight);   // zero row skipped
        Assert.Equal(1050m, doc.GrandTotal);
        Assert.Contains(doc.HeaderFields, f => f.Label == "Salesman" && f.Value == "S1 - Ravi");
    }

    [Fact]
    public void Sale_PaymentsFollowTenderSplit()
    {
        var doc = SaleBillDetailMapper.From(Sale(), "Store A");

        Assert.Equal(600m, Amount(doc.Payments, "Cash"));
        Assert.Equal(450m, Amount(doc.Payments, "UPI"));
        Assert.Equal(1050m, Amount(doc.Payments, BillDetailFormat.LabelPaid));
        Assert.DoesNotContain(doc.Payments, r => r.Label == BillDetailFormat.LabelDue);
    }

    [Fact]
    public void Sale_CreditBill_ShowsDue()
    {
        var d = Sale();
        d.PaymentSplits = new List<SalePaymentSplit>();
        d.PaymentMethod = "credit";
        d.IsCredit = true;
        d.PaidAmount = 0;

        var doc = SaleBillDetailMapper.From(d, null);

        Assert.Equal(1050m, Amount(doc.Payments, BillDetailFormat.LabelDue));
        Assert.DoesNotContain(doc.Payments, r => r.Label == "Cash");
        Assert.False(doc.HasScope);
    }

    [Fact]
    public void Sale_Estimate_HasNoPayments()
    {
        var doc = SaleBillDetailMapper.From(Sale(billType: "estimate"), "Store A");
        Assert.Equal("Estimate", doc.BillTypeLabel);
        Assert.False(doc.HasPayments);
    }

    [Fact]
    public void Sale_Cancelled_IsFlagged()
    {
        var doc = SaleBillDetailMapper.From(Sale(status: "cancelled"), "Store A");
        Assert.Equal("CANCELLED", doc.StatusLabel);
        Assert.True(doc.IsCancelled);
    }

    [Fact]
    public void Sale_TaxSummaryGroupsByRate()
    {
        var doc = SaleBillDetailMapper.From(Sale(), "Store A");
        var row = Assert.Single(doc.TaxSummary);
        Assert.Equal("GST 5%", row.Label);
        Assert.Equal(50m, row.Amount);
    }

    [Fact]
    public void Franchise_ScopeAndBuyerStore()
    {
        var doc = FranchiseBillDetailMapper.From(Sale(), "", "Franchise X");

        Assert.Equal(BillDetailFormat.TitleFranchiseSale, doc.Title);
        Assert.Equal($"{FranchiseBillDetailMapper.DefaultWarehouseName} -> Franchise X", doc.ScopeLabel);
        Assert.Equal("Buyer store", doc.Party.Heading);
        Assert.Equal("Franchise X", doc.Party.Name);
        Assert.DoesNotContain(doc.HeaderFields, f => f.Label == "Salesman");
    }

    [Fact]
    public void Purchase_IntraState_SplitsGstIntoCgstSgst()
    {
        var p = new PurchaseInvoice
        {
            BillNo = "P-1", Status = "confirmed", StateType = "Within State", BillType = "Credit",
            SupplierName = "Acme", TaxableAmount = 1000, GstAmount = 120, GrandTotal = 1120,
            Items = new List<PurchaseInvoiceItem>
            {
                new() { ProductName = "Jeans", Qty = 10, RateWithGst = 112, GstPercent = 12, TotalTaxable = 1000, TotalAmount = 1120 },
            },
        };

        var doc = PurchaseBillDetailMapper.From(p);

        Assert.Equal(60m, Amount(doc.Totals, BillDetailFormat.LabelCgst));
        Assert.Equal(60m, Amount(doc.Totals, BillDetailFormat.LabelSgst));
        Assert.DoesNotContain(doc.Totals, r => r.Label == BillDetailFormat.LabelIgst);
        Assert.Equal(120m, doc.Lines[0].Gst);
        Assert.Equal("Credit (payable)", doc.Payments.Single().Label);
        Assert.Equal("Supplier", doc.Party.Heading);
    }

    [Fact]
    public void Purchase_OutsideState_UsesIgst()
    {
        var p = new PurchaseInvoice { StateType = "Outside State", TaxableAmount = 100, GstAmount = 18, GrandTotal = 118, BillType = "Cash" };
        var doc = PurchaseBillDetailMapper.From(p);
        Assert.Equal(18m, Amount(doc.Totals, BillDetailFormat.LabelIgst));
        Assert.DoesNotContain(doc.Totals, r => r.Label == BillDetailFormat.LabelCgst);
        Assert.Equal("Cash", doc.Payments.Single().Label);
    }

    [Fact]
    public void SaleReturn_ExchangeGoesToSecondaryLines_SettlementToPayments()
    {
        var d = new SaleReturnDetail
        {
            ReferenceNumber = "SR-1", Status = "completed", ReturnMode = "exchange", ReturnType = "invoice",
            Store = new PopulatedRef { Id = "st1", Name = "Store A" },
            Summary = new SaleSummaryNested { FinalAmount = 500, TaxableAmount = 476.19m },
            ExchangeSummary = new SaleSummaryNested { FinalAmount = 800 },
            PriceDifference = 300,
            OriginalSale = new OriginalSaleRef { ReferenceNumber = "SI-9" },
            Items = new List<SaleReturnDetailItem> { new() { Qty = 1, RateWithoutGst = 476.19m, GstPercent = 5, TaxableAmount = 476.19m, GstAmount = 23.81m, TotalAmount = 500 } },
            ExchangeItems = new List<SaleReturnDetailItem> { new() { Qty = 1, RateWithoutGst = 800, TotalAmount = 800 } },
            Settlement = new SaleReturnSettlementInfo
            {
                Type = "cash", Direction = "collect_from_customer", Amount = 300, DueAmount = 100,
                CollectSplits = new List<SaleReturnCollectSplitInfo>
                {
                    new() { Method = "upi", Amount = 200, Account = new PopulatedRef { Id = "a1", Name = "HDFC" } },
                },
            },
        };

        var doc = SaleReturnBillDetailMapper.From(d);

        Assert.Equal(BillDetailFormat.TitleSaleReturn, doc.Title);
        Assert.Equal("Store A", doc.ScopeLabel);
        Assert.Single(doc.Lines);
        Assert.True(doc.HasSecondaryLines);
        Assert.Equal(SaleReturnBillDetailMapper.ExchangeItemsTitle, doc.SecondaryLinesTitle);
        Assert.Equal(500m, doc.GrandTotal);
        Assert.Equal(800m, Amount(doc.Totals, "Exchange total"));
        Assert.Equal("Cash · Collect from customer", doc.Payments[0].Label);
        var upi = doc.Payments.Single(r => r.Label == "UPI");
        Assert.Equal(200m, upi.Amount);
        Assert.Equal("HDFC", upi.Note);
        Assert.Equal(100m, Amount(doc.Payments, "Left due (udhaar)"));
        Assert.Contains(doc.HeaderFields, f => f.Label == "Original bill" && f.Value == "SI-9");
    }

    [Fact]
    public void SaleReturn_WarehouseScope_WhenNoStore()
    {
        var doc = SaleReturnBillDetailMapper.From(new SaleReturnDetail { Status = "completed" });
        Assert.Equal(SaleReturnBillDetailMapper.WarehouseScopeLabel, doc.ScopeLabel);
        Assert.False(doc.HasSecondaryLines);
    }

    [Fact]
    public void PurchaseReturn_MapsItemsAndSettlement()
    {
        var d = new PurchaseReturnDetail
        {
            ReferenceNumber = "PR-1", Status = "approved", ReturnType = "invoice", ReturnCategory = "partial_return",
            Supplier = new ReturnSupplierInfo { Name = "Acme", Mobile = "888" },
            Summary = new ReturnSummary { TaxableAmount = 200, GstAmount = 24, FinalAmount = 224 },
            Settlement = new ReturnSettlement { Type = "debit_note", Amount = 224 },
            Items = new List<PurchaseReturnDetailItem>
            {
                new() { Product = new ReturnProductInfo { Name = "Belt", Unit = "PCS" }, Qty = 2, RateWithGST = 112, GstPercent = 12,
                        TaxableAmount = 200, GstAmount = 24, TotalAmount = 224 },
            },
        };

        var doc = PurchaseReturnBillDetailMapper.From(d);

        Assert.Equal(BillDetailFormat.TitlePurchaseReturn, doc.Title);
        Assert.Equal("APPROVED", doc.StatusLabel);
        Assert.Equal("Belt", doc.Lines[0].Name);
        Assert.Equal(12m, Amount(doc.Totals, BillDetailFormat.LabelCgst));
        Assert.Equal(224m, doc.GrandTotal);
        Assert.Equal("Debit note", doc.Payments.Single().Label);
        Assert.Contains(doc.HeaderFields, f => f.Label == "Category" && f.Value == "Partial return");
    }

    [Fact]
    public void Format_Helpers()
    {
        Assert.Equal("Collect from customer", BillDetailFormat.Humanize("collect_from_customer"));
        Assert.Equal("UPI", BillDetailFormat.TenderLabel("UPI"));
        Assert.Equal("—", BillDetailFormat.StatusLabel(null));
        var (c, s) = BillDetailFormat.SplitIntraState(25.01m);
        Assert.Equal(25.01m, c + s);
    }
}
