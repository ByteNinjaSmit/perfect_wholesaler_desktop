using System.Text.Json;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.ViewModels.Billing;
using Xunit;

namespace POS.Client.Tests.Billing;

public class ProductScanRankingTests
{
    private sealed record Hit(string Name, string Barcode);

    private static List<Hit> Rank(string query, params Hit[] hits)
        => ProductScanResolver.RankByQuery(hits, query, h => h.Barcode, h => h.Name);

    [Fact]
    public void ExactBarcode_BeatsAnEarlierPartialHit()
    {
        var ranked = Rank("1234",
            new Hit("Soap long", "12345678"),
            new Hit("Soap", "1234"));

        Assert.Equal("1234", ranked[0].Barcode);
    }

    [Fact]
    public void ExactBarcode_IsTrimmedAndCaseInsensitive()
    {
        var ranked = Rank(" ab12 ", new Hit("X", "ab123"), new Hit("Y", "AB12"));
        Assert.Equal("Y", ranked[0].Name);
    }

    [Fact]
    public void Order_IsExact_BarcodePrefix_NamePrefix_BarcodeContains_Rest()
    {
        var ranked = Rank("12",
            new Hit("Other", "999"),
            new Hit("Zed", "x12y"),
            new Hit("12 pack", "555"),
            new Hit("Pre", "1299"),
            new Hit("Exact", "12"));

        Assert.Equal(new[] { "Exact", "Pre", "12 pack", "Zed", "Other" }, ranked.Select(h => h.Name));
    }

    [Fact]
    public void SameRank_KeepsServerOrder()
    {
        var ranked = Rank("zz", new Hit("A", "1"), new Hit("B", "2"), new Hit("C", "3"));
        Assert.Equal(new[] { "A", "B", "C" }, ranked.Select(h => h.Name));
    }

    [Fact]
    public void EmptyQuery_RanksNothingAndKeepsOrder()
    {
        var ranked = Rank("  ", new Hit("A", "1"), new Hit("B", ""));
        Assert.Equal(new[] { "A", "B" }, ranked.Select(h => h.Name));
    }

    [Theory]
    [InlineData("8901234", "890", true)]
    [InlineData("8901234", "8901234", true)]
    [InlineData("8901234", "901", false)]
    [InlineData("", "8", false)]
    [InlineData("8901", "", false)]
    public void BarcodeStartsWith_IsPrefixOnly(string barcode, string query, bool expected)
        => Assert.Equal(expected, ProductScanResolver.BarcodeStartsWith(barcode, query));
}

public class PaymentTenderPrefillTests
{
    [Theory]
    [InlineData("Cash", 500, 0, 0)]
    [InlineData("UPI", 0, 500, 0)]
    [InlineData("Credit", 0, 0, 500)]
    public void NoDeposit_PutsTheWholeBillInTheBillTypeTender(string billType, double cash, double bank, double credit)
    {
        var p = PaymentTenderPrefill.Compute(500m, billType, false, null);
        Assert.Equal(new TenderPrefill((decimal)cash, (decimal)bank, (decimal)credit), p);
    }

    [Fact]
    public void CashBill_DepositBelowBill_PrefillsCash_AndRemainderDefaultsToCredit()
    {
        var p = PaymentTenderPrefill.Compute(1000m, "Cash", false, 400m);
        Assert.Equal(new TenderPrefill(400m, 0m, 600m), p);
    }

    [Fact]
    public void CashBill_DepositAboveBill_IsCappedAtTheBill_ChangeIsNotATender()
    {
        var p = PaymentTenderPrefill.Compute(1000m, "Cash", false, 1500m);
        Assert.Equal(new TenderPrefill(1000m, 0m, 0m), p);
        Assert.Equal(500m, PaymentTenderPrefill.Change(1500m, 1000m));
    }

    [Fact]
    public void UpiBill_DepositGoesToTheBankTender()
    {
        var p = PaymentTenderPrefill.Compute(1000m, "UPI", false, 700m);
        Assert.Equal(new TenderPrefill(0m, 700m, 300m), p);
    }

    [Fact]
    public void CreditCheckbox_WithoutDeposit_MakesTheWholeBillCredit()
    {
        Assert.Equal(new TenderPrefill(0m, 0m, 800m), PaymentTenderPrefill.Compute(800m, "Cash", true, null));
    }

    [Fact]
    public void CreditCheckbox_WithTypedDeposit_DepositIsPaid_RestIsCredit()
    {
        Assert.Equal(new TenderPrefill(300m, 0m, 500m), PaymentTenderPrefill.Compute(800m, "Cash", true, 300m));
    }

    [Fact]
    public void Estimate_OwesAndPaysNothing()
        => Assert.Equal(new TenderPrefill(0m, 0m, 0m), PaymentTenderPrefill.Compute(800m, "Estimate", false, null));

    [Theory]
    [InlineData(-50, 1000, 0)]
    [InlineData(1000, 1000, 0)]
    [InlineData(1250, 1000, 250)]
    public void Change_IsDepositMinusBill_NeverNegative(double deposit, double total, double expected)
        => Assert.Equal((decimal)expected, PaymentTenderPrefill.Change((decimal)deposit, (decimal)total));

    [Fact]
    public void NegativeDeposit_IsTreatedAsZeroPaid()
        => Assert.Equal(new TenderPrefill(0m, 0m, 100m), PaymentTenderPrefill.Compute(100m, "Cash", false, -20m));

    [Fact]
    public void Tenders_AlwaysAddUpToTheBill()
    {
        foreach (var type in new[] { "Cash", "UPI", "Credit" })
        foreach (var deposit in new decimal?[] { null, 0m, 33.33m, 100m, 250m })
        {
            var p = PaymentTenderPrefill.Compute(100m, type, false, deposit);
            Assert.Equal(100m, p.Cash + p.Bank + p.Credit);
        }
    }
}

public class WarehouseContextDeserializationTests
{
    [Fact]
    public void Context_WithNumericNextBillNo_Deserializes_SoTheWarehouseResolves()
    {
        // The server sends nextBillNo as a JSON number; a plain string property threw and left the Firm box empty.
        const string json = """{"warehouse":{"id":"w1","name":"Main Warehouse"},"nextBillNo":125}""";
        var ctx = JsonSerializer.Deserialize<WarehouseSaleContext>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal("w1", ctx!.Warehouse!.Id);
        Assert.Equal("Main Warehouse", ctx.Warehouse.Name);
        Assert.Equal("125", ctx.NextBillNo);
    }

    [Fact]
    public void Context_WithNullNextBillNo_StillResolvesTheWarehouse()
    {
        const string json = """{"warehouse":{"id":"w1","name":"Main Warehouse"},"nextBillNo":null}""";
        var ctx = JsonSerializer.Deserialize<WarehouseSaleContext>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal("w1", ctx!.Warehouse!.Id);
        Assert.True(string.IsNullOrEmpty(ctx.NextBillNo));
    }

    [Fact]
    public async Task WarehouseLocationSource_ResolvesTheSingleWarehouse_AsAFixedNonEditableLocation()
    {
        var api = new FakeWarehouseSalesApi { Context = new WarehouseSaleContext { Warehouse = new WarehouseSaleContextWarehouse { Id = "w1", Name = "Main Warehouse" } } };
        var source = new WarehouseLocationSource(api, null!, null!);

        var loaded = await source.LoadAsync();

        Assert.Equal("w1", loaded.Selected!.Id);
        Assert.False(loaded.Editable);
        Assert.Null(source.ScopeStoreId(loaded.Selected.Id));   // company-level scope: no store drawer
    }
}
