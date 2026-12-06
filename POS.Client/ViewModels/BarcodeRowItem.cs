using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels;

/// <summary>
/// One editable row in the bulk barcode screen. Constructed from either a Product
/// (product-master fallback) or an InventoryItem (scope-aware, preferred).
/// </summary>
public partial class BarcodeRowItem : ObservableObject
{
    [ObservableProperty] private int _quantity;

    public Product? Product  { get; }
    public string   Name     { get; }
    public string   Barcode  { get; }
    public int      Stock    { get; }
    public decimal  Price    { get; }
    public string   PriceText => Price > 0 ? $"₹{Price:0.00}" : "";

    public BarcodeRowItem(Product product)
    {
        Product = product;
        Name    = product.Name;
        Barcode = product.Barcode;
        Stock   = product.Stock;
        Price   = product.RetailRate > 0 ? product.RetailRate : product.Mrp;
    }

    public BarcodeRowItem(InventoryItem item)
    {
        Name    = item.ProductName;
        Barcode = item.Barcode;
        Stock   = (int)item.AvailableQty;
        Price   = item.RetailRate > 0 ? item.RetailRate : item.Mrp;
    }

    public BarcodeLabelItem ToLabelItem() => new()
    {
        Name          = Name,
        Barcode       = Barcode,
        PriceText     = PriceText,
        Quantity      = Quantity,
        RetailRate    = Price > 0 ? Price : null,
        Mrp           = Product?.Mrp > 0 ? Product.Mrp : null,
        WholesaleRate = Product?.WholesaleRate > 0 ? Product.WholesaleRate : null,
        Unit          = Product?.Unit,
        HsnCode       = Product?.HsnCode,
        GstPercent    = Product?.GstPercent > 0 ? Product.GstPercent : null,
        Sku           = Product?.Id,
        PackedDate    = POS.Client.Helpers.IstDateTime.Today
    };
}
