using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels;

/// <summary>
/// One editable row in the bulk barcode screen: a product plus how many labels to print for it.
/// Read-only display values are projected from the wrapped <see cref="Product"/>.
/// </summary>
public partial class BarcodeRowItem : ObservableObject
{
    public Product Product { get; }

    [ObservableProperty] private int _quantity;

    public BarcodeRowItem(Product product) => Product = product;

    public string Name => Product.Name;
    public string Barcode => Product.Barcode;
    public int Stock => Product.Stock;

    /// <summary>Retail rate when present, otherwise MRP — same precedence as the single-label screen.</summary>
    public decimal Price => Product.RetailRate > 0 ? Product.RetailRate : Product.Mrp;
    public string PriceText => Price > 0 ? $"₹{Price:0.00}" : "";

    /// <summary>Maps this row to the flat DTO consumed by <see cref="BarcodeLabelPrinter"/>.</summary>
    public BarcodeLabelItem ToLabelItem() => new()
    {
        Name = Name,
        Barcode = Barcode,
        PriceText = PriceText,
        Quantity = Quantity
    };
}
