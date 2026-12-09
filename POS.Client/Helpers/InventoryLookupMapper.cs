using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Maps a warehouse inventory row to the <see cref="StoreProductLookup"/> shape the billing
/// search dropdown and entry row already understand, so the XAML templates stay unchanged.
/// </summary>
public static class InventoryLookupMapper
{
    public static StoreProductLookup? ToLookup(InventoryItem? item)
    {
        if (item?.Product == null) return null;

        return new StoreProductLookup
        {
            Product = new StoreProductInfo
            {
                Id         = item.Product.Id,
                Name       = item.Product.Name,
                Barcode    = item.Product.Barcode,
                Unit       = item.Product.Unit,
                GstPercent = item.Product.GstPercent,
            },
            AvailableQty = item.AvailableQty,
            Pricing = new StoreProductPricing
            {
                Mrp             = item.Mrp,
                RetailRate      = item.RetailRate,
                WholesaleRate   = item.WholesaleRate,
                DiscountPercent = item.Pricing?.DiscountPercent ?? 0m,
            },
        };
    }

    public static List<StoreProductLookup> ToLookups(IEnumerable<InventoryItem> items)
        => items.Select(ToLookup).OfType<StoreProductLookup>().ToList();
}
