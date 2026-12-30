using System.Text.Json;
using POS.Client.Helpers.BillDetail;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.BillDetail;

/// <summary>Sale-return and sale-refund details: the server's JSON, the viewer document and the reprint.</summary>
public class ReturnAndRefundDetailTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private const string ReturnJson = """
        {
          "_id": "r1", "referenceNumber": "12", "billNo": 124, "status": "completed",
          "returnMode": "exchange_with_diff", "returnType": "invoice", "reasonCode": "size_issue",
          "damageDisposition": "restock", "totalQty": 2, "priceDifference": 150,
          "summary": { "finalAmount": 500 }, "exchangeSummary": { "finalAmount": 650 },
          "settlement": { "type": "cash", "direction": "collect_from_customer", "amount": 150, "refundMode": "cash", "accountId": { "_id": "a1", "name": "Counter" } },
          "items": [ { "productId": "p1", "productName": "Cotton Shirt", "barcode": "8901", "qty": 2,
                       "rateWithoutGST": 238.10, "rateWithGST": 260, "retailRate": 260, "totalAmount": 500 } ],
          "exchangeItems": [ { "productId": "p2", "productName": "Denim Jeans", "qty": 1,
                       "rateWithoutGST": 650, "rateWithGST": 700, "totalAmount": 650 } ]
        }
        """;

    private static SaleReturnDetail Return(string json = ReturnJson) => JsonSerializer.Deserialize<SaleReturnDetail>(json, Web)!;

    [Fact]
    public void Return_ShowsItemNamesRatesAndPlainWords()
    {
        var doc = SaleReturnBillDetailMapper.From(Return());

        Assert.Equal("Cotton Shirt", doc.Lines[0].Name);
        Assert.Equal("Barcode 8901", doc.Lines[0].Note);
        Assert.Equal(260m, doc.Lines[0].Rate);
        Assert.Equal("Denim Jeans", doc.SecondaryLines[0].Name);
        Assert.Equal(string.Empty, doc.SecondaryLines[0].Note);
        Assert.Equal(700m, doc.SecondaryLines[0].Rate);
        Assert.Equal("Walk-in", doc.Party.Name);
        Assert.Equal("Exchange + diff · Against invoice", doc.BillTypeLabel);
        Assert.Contains(doc.HeaderFields, f => f.Label == "Reason" && f.Value == "Size issue");
        Assert.Contains(doc.HeaderFields, f => f.Label == "Disposition" && f.Value == "Restock (back on shelf)");
        Assert.Equal(150m, doc.Totals.Single(t => t.Label == SaleReturnBillDetailMapper.LabelPriceDifference).Amount);
        // One tender and no split legs: the money taken now is spelled out.
        Assert.Equal(150m, doc.Payments.Single(p => p.Label == SaleReturnBillDetailMapper.LabelCollectedNow).Amount);
        Assert.Equal("Cash · Counter", doc.Payments[0].Note);
    }

    [Fact]
    public void Return_FromAnOlderServer_NumbersTheItems()
    {
        var doc = SaleReturnBillDetailMapper.From(Return(
            """{ "items": [ { "productId": "p1", "qty": 1, "rateWithoutGST": 100 }, { "productId": "p2", "qty": 1 } ] }"""));

        Assert.Equal(new[] { "Item 1", "Item 2" }, doc.Lines.Select(l => l.Name));
        Assert.Equal(100m, doc.Lines[0].Rate);
    }

    [Fact]
    public void Reprint_UsesTheRealNameAndTheRateOfTheOriginalSlip()
    {
        var print = SaleReturnModuleViewModel.BuildPrintFromDetail(Return());

        var back = Assert.Single(print.Items);
        Assert.Equal(("Cotton Shirt", 2m, 250m, 500m), (back.ProductName, back.Qty, back.Rate, back.Amount));
        var given = Assert.Single(print.ExchangeItems);
        Assert.Equal(("Denim Jeans", 650m, 650m), (given.ProductName, given.Rate, given.Amount));
    }

    private const string PopulatedRefundJson = """
        {
          "_id": "f1", "referenceNumber": "SRF-3", "status": "completed", "refundDate": "2026-12-30T06:00:00.000Z",
          "storeId": { "_id": "s1", "name": "Sangamner" }, "warehouseId": null,
          "customer": { "name": "", "mobile": "9999999999" }, "totalQty": 3, "totalAmount": 780, "notes": "Lost bill",
          "createdBy": { "_id": "u1", "name": "Asha", "username": "asha" },
          "payments": [ { "method": "cash", "amount": 300, "accountId": { "_id": "a1", "name": "Counter" } },
                        { "method": "upi", "amount": 480, "accountId": { "_id": "a2", "name": "SBI UPI" } } ],
          "items": [ { "productName": "Kurta", "unit": "pcs", "qty": 3, "rate": 260, "amount": 780,
                       "reasonCode": "damaged", "disposition": "damage_stock" } ]
        }
        """;

    [Fact]
    public void Refund_DetailsShowEveryLineThePayoutAndWhoMadeIt()
    {
        var doc = SaleRefundBillDetailMapper.From(JsonSerializer.Deserialize<SaleRefundRecord>(PopulatedRefundJson, Web)!);

        Assert.Equal(("Sale Refund", "SRF-3", "COMPLETED", "Sangamner"), (doc.Title, doc.BillNo, doc.StatusLabel, doc.ScopeLabel));
        Assert.Equal(("Walk-in", "9999999999"), (doc.Party.Name, doc.Party.Mobile));
        var line = Assert.Single(doc.Lines);
        Assert.Equal(("Kurta", 3m, 260m, 780m), (line.Name, line.Qty, line.Rate, line.Total));
        Assert.Equal("Damaged → Damaged (dead stock)", line.Note);
        Assert.Equal(new[] { ("Cash", 300m, "Counter"), ("UPI", 480m, "SBI UPI") },
            doc.Payments.Select(p => (p.Label, p.Amount, p.Note)));
        Assert.Contains(doc.HeaderFields, f => f.Label == SaleRefundBillDetailMapper.LabelNotes && f.Value == "Lost bill");
        Assert.Contains(doc.HeaderFields, f => f.Label == SaleRefundBillDetailMapper.LabelMadeBy && f.Value == "Asha");
        Assert.Equal(780m, Assert.Single(doc.Totals).Amount);
    }

    [Fact]
    public void Refund_WithPlainIds_StillReadsAndHidesTheUnknownNames()
    {
        var record = JsonSerializer.Deserialize<SaleRefundRecord>("""
            { "_id": "f1", "createdBy": "u1", "warehouseId": { "_id": "w1", "name": "Main Warehouse" },
              "payments": [ { "method": "bank", "amount": 10, "accountId": "a1" } ], "items": [] }
            """, Web)!;

        Assert.Equal("a1", record.Payments[0].Account!.Id);
        Assert.Equal("u1", record.CreatedBy!.Id);
        var doc = SaleRefundBillDetailMapper.From(record);
        Assert.Equal("Main Warehouse", doc.ScopeLabel);
        Assert.Equal(string.Empty, doc.Payments[0].Note);
        Assert.DoesNotContain(doc.HeaderFields, f => f.Label == SaleRefundBillDetailMapper.LabelMadeBy);
    }

    [Fact]
    public void ItemGrid_HidesColumnsThatAreEmptyOnEveryLine()
    {
        var refundLike = BillLineColumns.From(new[] { new BillDetailLine { Qty = 1, Rate = 10, Total = 10, Unit = "pcs" } });
        Assert.Equal(new BillLineColumns(Free: false, Unit: true, Mrp: false, Discount: false, GstPercent: false, Taxable: false, Gst: false), refundLike);

        var mixed = BillLineColumns.From(new[]
        {
            new BillDetailLine { Qty = 1 },
            new BillDetailLine { FreeQty = 1, Mrp = 5, DiscountPercent = 2, GstPercent = 5, Taxable = 4, Gst = 1 },
        });
        Assert.Equal(new BillLineColumns(true, false, true, true, true, true, true), mixed);
    }
}
