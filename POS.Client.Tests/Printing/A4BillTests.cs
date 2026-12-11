using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;
using POS.Client.Models;
using POS.Client.Models.Printing;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Views;
using POS.Client.Views.Common.Printing;
using Xunit;

namespace POS.Client.Tests.Printing;

/// <summary>Money rules, texts and balance rows of the shared A4 bill.</summary>
public class A4BillTests
{
    private sealed class Balance(BillBalance reply) : IBillBalanceService
    {
        public string? DocType { get; private set; }
        public Task<BillBalance> GetAsync(string docType, string documentId)
        {
            DocType = docType;
            return Task.FromResult(reply);
        }
    }

    private static SalesPrintData Reference() => new()
    {
        BillNo = "EST-16984", BillType = "Estimate", FirmGstin = "03DYGPA2744J1ZP", CustomerName = "A",
        CustomerMobile = "9999999999",
        Items = Enumerable.Range(1, 7).Select(i => new SaleInvoiceItem
        {
            No = i, ProductName = $"Item {i}", Unit = "nos", Qty = 120, TaxableRate = 180,
            TotalTaxable = 21600, TotalAmount = 21600, GstPercent = 5,
        }).ToList(),
        Cgst = 1680, Sgst = 1680, BillDiscount = 16800, GrandTotal = 137760, PaidAtBilling = 0,
    };

    private static decimal Amount(A4BillModel m, string label) => m.Lines.Single(l => l.Label == label).Amount;

    /// <summary>Sub total - discount + taxes + freight + round off must be the printed total, to the paisa.</summary>
    private static void AssertAddsUp(A4BillModel m)
    {
        var sum = m.Lines.Where(l => l.Label != "Amount" && !l.IsRule)
            .Sum(l => l.Style == A4LineStyle.Paren ? -l.Amount : l.Amount);
        Assert.Equal(m.Total, sum);
        Assert.Equal(m.Items.Sum(i => i.Amount), Amount(m, "Sub Total"));
    }

    [Fact]
    public void Reference_bill_prints_the_reference_numbers() => WpfStaHost.Run(() =>
    {
        var m = A4BillMapper.FromSale(Reference(), PrintDocKeys.SaleInvoice);

        Assert.Equal("ESTIMATE", m.Title);
        Assert.Equal("Estimate To:", m.PartyHeading);
        Assert.Equal("03-Punjab", m.PlaceOfSupply);
        Assert.Equal("DYGPA2744J", m.FirmPan);
        Assert.Contains("Mobile: 9999999999", m.PartyLines);
        Assert.Equal(new[] { "Sub Total", "Discount On Sale", "", "Amount", "HALF GST", "HALF GST" }, m.Lines.Select(l => l.Label));
        Assert.Equal("1,51,200.00", m.Lines[0].AmountText);
        Assert.Equal("(16,800.00)", m.Lines[1].AmountText);
        Assert.Equal("1,34,400.00", m.Lines[3].AmountText);
        Assert.Equal("840.00", m.TotalQtyText);
        Assert.Equal("₹1,37,760.00", m.TotalText);
        Assert.Equal("One Lakh Thirty Seven Thousand Seven Hundred Sixty Only", m.AmountInWords);
        AssertAddsUp(m);

        var withBalance = A4BillMath.WithBalance(m, -59008.15m, 78751.85m)!;
        Assert.Equal("₹ -59,008.15", withBalance.PreviousBalanceText);
        Assert.Equal("₹78,751.85", withBalance.OutstandingText);
        Assert.Null(A4BillMath.WithBalance(m, -59008.15m, -59008.15m));   // books that disagree are not printed
    });

    [Fact]
    public void Tax_invoice_names_the_rate_only_when_every_line_shares_it() => WpfStaHost.Run(() =>
    {
        var data = Reference();
        data.BillType = "invoice";
        data.CopyLabel = "OFFICE COPY";
        var same = A4BillMapper.FromSale(data, PrintDocKeys.WarehouseSale);
        Assert.Equal("TAX INVOICE - OFFICE COPY", same.Title);
        Assert.Contains(same.Lines, l => l.Label == "HALF GST (CGST @2.5%)");
        Assert.Contains(same.Lines, l => l.Label == "HALF GST (SGST @2.5%)");

        data.Items[0].GstPercent = 12;
        var mixed = A4BillMapper.FromSale(data, PrintDocKeys.WarehouseSale);
        Assert.Equal(2, mixed.Lines.Count(l => l.Label == "HALF GST"));
    });

    [Fact]
    public void Random_bills_always_add_up() => WpfStaHost.Run(() =>
    {
        var random = new Random(7);
        var rates = new[] { 0m, 5m, 12m, 18m, 28m };
        for (var bill = 0; bill < 500; bill++)
        {
            var items = Enumerable.Range(1, random.Next(1, 15)).Select(i =>
            {
                var net = random.Next(100, 500000) / 100m;
                decimal gstPercent = rates[random.Next(rates.Length)], qty = random.Next(1, 40);
                var taxableRate = Math.Round(net / (1 + gstPercent / 100m), 4);
                var taxable = Math.Round(taxableRate * qty, 2);
                return new SaleInvoiceItem
                {
                    No = i, Qty = qty, TaxableRate = taxableRate, TotalTaxable = taxable, GstPercent = gstPercent,
                    GstAmount = Math.Round(taxable * gstPercent / 100m, 2), TotalAmount = Math.Round(net * qty, 2),
                };
            }).ToList();
            var subtotal = items.Sum(i => i.TotalAmount);
            var discount = Math.Round(subtotal * random.Next(0, 10) / 100m, 2);
            var freight = random.Next(0, 3) * 50m;
            var final = Math.Round(subtotal - discount + freight);
            var half = Math.Round(items.Sum(i => i.GstAmount) / 2m, 2);
            var paid = random.Next(0, 2) == 0 ? final : Math.Round(final / 3m, 2);

            var m = A4BillMapper.FromSale(new SalesPrintData
            {
                BillType = "invoice", Items = items, Cgst = half, Sgst = half, BillDiscount = discount,
                FreightCharges = freight, GrandTotal = final, PaidAtBilling = paid,
            }, PrintDocKeys.SaleInvoice);

            AssertAddsUp(m);
            Assert.Equal(m.Total, m.Paid + m.Balance);
            Assert.True(Math.Abs(m.Lines.FirstOrDefault(l => l.Label == "Round Off")?.Amount ?? 0) < 1.5m);
            var b = A4BillMath.WithBalance(m, 100.55m, 100.55m + m.Balance)!;
            Assert.Equal(b.PreviousBalance + b.Balance, b.Outstanding);
        }
    });

    [Fact]
    public void Inter_state_purchase_prints_one_igst_line_and_free_quantity_in_the_description() => WpfStaHost.Run(() =>
    {
        var m = A4BillMapper.FromPurchase(new PurchasePrintData
        {
            StateType = "Outside State", GrandTotal = 1180, GstAmount = 180, TotalDiscount = 40, BillDiscount = 0,
            Items = new() { new PurchaseInvoiceItem { ProductName = "Cloth", Qty = 10, FreeQty = 2, TaxableRate = 100, TotalTaxable = 1000, TotalAmount = 1180, GstPercent = 18 } },
        });
        Assert.Equal(180, Amount(m, "IGST"));
        Assert.DoesNotContain(m.Lines, l => l.Label.StartsWith("HALF") || l.Style == A4LineStyle.Paren);
        Assert.Equal("Cloth + 2 free", m.Items[0].Description);
        Assert.Equal(10, m.TotalQty);
        AssertAddsUp(m);
    });

    [Fact]
    public void Old_bill_without_cgst_and_sgst_splits_the_line_gst_exactly() => WpfStaHost.Run(() =>
    {
        var m = A4BillMapper.FromSale(new SalesPrintData
        {
            BillType = "invoice", GrandTotal = 100.01m,
            Items = new() { new SaleInvoiceItem { Qty = 1, TotalTaxable = 95.24m, GstAmount = 4.77m, TotalAmount = 100.01m, GstPercent = 5 } },
        }, PrintDocKeys.SaleInvoice);
        Assert.Equal(new[] { 2.38m, 2.39m }, m.Lines.Where(l => l.Label.StartsWith("HALF")).Select(l => l.Amount));
        AssertAddsUp(m);
    });

    [Fact]
    public void Sale_return_with_exchange_shows_the_net_and_what_was_collected() => WpfStaHost.Run(() =>
    {
        var m = A4BillMapper.FromSaleReturn(new SaleReturnPrintData
        {
            ReturnNo = "SR1", ReturnTotal = 399, ExchangeTotal = 999, SettlementDirection = "collect_from_customer",
            SettlementAmount = 600, MoneyMoved = 500,
            Items = new() { new SaleReturnPrintRow { Qty = 1, Rate = 399, Amount = 399, Taxable = 380, Gst = 19, GstPercent = 5 } },
            ExchangeItems = new() { new SaleReturnPrintRow { Qty = 1, Rate = 951.43m, Amount = 999 } },
        });
        Assert.Equal("CREDIT NOTE", m.Title);
        Assert.Equal(999, m.TailTable!.Rows[0].Rate);
        Assert.Equal(600, m.TailTable.Footer[1].Amount);
        Assert.Equal("Received", m.PaidLabel);
        Assert.Equal(100, m.Balance);
        AssertAddsUp(m);
        Assert.Equal(150, A4BillMath.WithBalance(m, 50, 150)!.Outstanding);
    });

    [Fact]
    public void Return_credited_to_the_account_reduces_the_outstanding() => WpfStaHost.Run(() =>
    {
        var m = A4BillMapper.FromPurchaseReturn(new PurchaseReturnPrintData
        {
            SettlementType = "debit_note", GrandTotal = 105,
            Items = new() { new PurchaseReturnPrintRow { Qty = 1, Rate = 105, Amount = 105, Taxable = 100, Gst = 5, GstPercent = 5 } },
        });
        Assert.Equal(105, m.Balance);
        Assert.Equal(895, A4BillMath.WithBalance(m, 1000, 895)!.Outstanding);
    });

    [Fact]
    public void Paid_on_a_reprint_ignores_later_settlements()
    {
        var detail = new SaleDetail { BillType = "invoice", PaidAmount = 900 };
        detail.PaymentSplits.Add(new SalePaymentSplit { Method = "cash", Amount = 400 });
        detail.PaymentSplits.Add(new SalePaymentSplit { Method = "credit", Amount = 600 });
        detail.PaymentSplits.Add(new SalePaymentSplit { Method = "cash", Amount = 500, Kind = "settlement" });
        Assert.Equal(400, SaleReceiptBuilder.PaidAtBilling(detail));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Balance_rows_print_only_with_an_answer(bool available) => WpfStaHost.Run(() =>
    {
        var previous = A4BillBalance.Service;
        var service = new Balance(available
            ? new BillBalance { Available = true, PreviousBalance = 10, Outstanding = 137770 }
            : BillBalance.Unavailable(BillBalanceConstants.ReasonUnreachable));
        A4BillBalance.Service = () => service;
        try
        {
            var res = Application.Current.Resources;
            if (res.Count == 0 && res.MergedDictionaries.Count == 0)
                Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var document = new A4BillDocument();
            document.Show(A4BillMapper.FromSale(Reference(), PrintDocKeys.SaleInvoice));
            A4BillBalance.ApplyAsync(document, PrintDocKeys.SaleInvoice, "id1").GetAwaiter().GetResult();

            Assert.Equal("sale", service.DocType);
            Assert.Equal(available, document.Model!.HasBalanceRows);
            Assert.Equal(available ? string.Empty : "Previous balance not printed: the server did not answer", document.Notice);
        }
        finally { A4BillBalance.Service = previous; }
    });

    [Fact]
    public void Every_bill_document_has_a_balance_type_except_the_no_bill_refund()
    {
        Assert.Equal("sale", BillBalanceConstants.DocType(PrintDocKeys.SaleInvoice));
        foreach (var key in new[] { PrintDocKeys.WarehouseSale, PrintDocKeys.FranchiseSale, PrintDocKeys.FranchisePurchase,
                     PrintDocKeys.Purchase, PrintDocKeys.SaleReturn, PrintDocKeys.PurchaseReturn })
            Assert.Equal(key, BillBalanceConstants.DocType(key));
        Assert.Null(BillBalanceConstants.DocType(PrintDocKeys.SaleRefund));
    }
}
