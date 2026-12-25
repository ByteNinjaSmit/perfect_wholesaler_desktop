using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.ViewModels.OpeningStock;
using Xunit;

namespace POS.Client.Tests.Stock;

/// <summary>Opening stock: every starred field is needed, and an entry whose stock moved stays.</summary>
public class OpeningStockRulesTests
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private static OpeningStockLine Line(decimal cost = 500, decimal mrp = 700, decimal retail = 650, decimal wholesale = 600) =>
        new(new Product { Id = "p1", Name = "SHIRT", PurchaseRate = cost, Mrp = mrp, RetailRate = retail, WholesaleRate = wholesale }, isWarehouse: true);

    private static string? Validate(OpeningStockLine line) =>
        OpeningStockRules.Validate(true, Today, Today, "count", new[] { line });

    [Fact]
    public void FullyPricedLine_CanBeSaved() => Assert.Null(Validate(Line()));

    [Fact]
    public void EveryMissingField_IsNamedAtOnce()
    {
        var problem = Validate(Line(mrp: 0, wholesale: 0));

        Assert.StartsWith("\"SHIRT\": enter MRP, Wholesale.", problem);
    }

    [Theory]
    [InlineData(0, 700, 650, 600, "Cost Rate")]
    [InlineData(500, 0, 650, 600, "MRP")]
    [InlineData(500, 700, 0, 600, "Retail")]
    [InlineData(500, 700, 650, 0, "Wholesale")]
    public void ZeroRate_BlocksSaving(int cost, int mrp, int retail, int wholesale, string field) =>
        Assert.Equal(new[] { field }, OpeningStockRules.MissingFields(Line(cost, mrp, retail, wholesale)));

    [Fact]
    public void ZeroQuantity_BlocksSaving()
    {
        var line = Line();
        line.Qty = 0;

        Assert.Equal(new[] { "Qty" }, OpeningStockRules.MissingFields(line));
    }

    [Fact]
    public void SellingRateAboveMrp_IsStillRefused() => Assert.Contains("above MRP", Validate(Line(retail: 701)));

    [Theory]
    [InlineData("posted", true, true, false)]
    [InlineData("posted", false, false, true)]
    [InlineData("posted", null, true, false)]      // reply of an older server
    [InlineData("cancelled", false, false, false)]
    public void Entry_IsCancellableOnlyUntilItsStockMoves(string status, bool? canCancel, bool cancellable, bool locked)
    {
        var entry = new OpeningStockEntry { Status = status, CanCancel = canCancel };

        Assert.Equal(cancellable, entry.IsCancellable);
        Assert.Equal(locked, entry.IsLockedByMovement);
        Assert.Equal(locked, entry.Description.Contains("Use Stock Reduction"));
    }
}
