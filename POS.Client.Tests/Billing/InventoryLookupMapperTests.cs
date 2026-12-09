using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Billing;

public class InventoryLookupMapperTests
{
    [Fact]
    public void Maps_ProductPricingAndAvailableQty()
    {
        var item = new InventoryItem
        {
            AvailableQty = 42,
            Product = new InventoryProduct { Id = "p1", Name = "Soap", Barcode = "8901", Unit = "pcs", GstPercent = 18 },
            Pricing = new InventoryPricing { Mrp = 120, RetailRate = 100, WholesaleRate = 80, PurchaseRate = 60, DiscountPercent = 5 },
        };

        var lookup = InventoryLookupMapper.ToLookup(item)!;

        Assert.Equal("p1", lookup.Product!.Id);
        Assert.Equal("Soap", lookup.Product.Name);
        Assert.Equal("8901", lookup.Product.Barcode);
        Assert.Equal("pcs", lookup.Product.Unit);
        Assert.Equal(18, lookup.Product.GstPercent);
        Assert.Equal(42, lookup.AvailableQty);
        Assert.Equal(120, lookup.Pricing!.Mrp);
        Assert.Equal(100, lookup.Pricing.RetailRate);
        Assert.Equal(80, lookup.Pricing.WholesaleRate);
        Assert.Equal(5, lookup.Pricing.DiscountPercent);
    }

    [Fact]
    public void NullOrProductless_MapsToNull_AndListSkipsThem()
    {
        Assert.Null(InventoryLookupMapper.ToLookup(null));
        Assert.Null(InventoryLookupMapper.ToLookup(new InventoryItem()));

        var list = InventoryLookupMapper.ToLookups(new[]
        {
            new InventoryItem(),
            new InventoryItem { Product = new InventoryProduct { Id = "p2" } },
        });
        Assert.Equal("p2", Assert.Single(list).Product!.Id);
    }
}
