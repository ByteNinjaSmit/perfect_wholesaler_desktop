using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.Models;

public partial class PurchaseInvoiceItem : ObservableObject
{
    [ObservableProperty] private int     _no;
    [ObservableProperty] private string  _productId    = string.Empty;
    [ObservableProperty] private string  _productName  = string.Empty;
    [ObservableProperty] private string  _unit         = string.Empty;
    [ObservableProperty] private string  _batch        = string.Empty;
    [ObservableProperty] private string  _size         = string.Empty;
    [ObservableProperty] private string  _manufacturer = string.Empty;
    [ObservableProperty] private decimal _qty;
    [ObservableProperty] private decimal _freeQty;
    [ObservableProperty] private decimal _mrp;
    [ObservableProperty] private decimal _discountPercent;
    [ObservableProperty] private decimal _discountAmount;
    [ObservableProperty] private decimal _grossRate;      // pre-GST rate as entered, BEFORE the supplier discount (what the server expects)
    [ObservableProperty] private decimal _taxableRate;    // pre-GST purchase rate (after supplier discount)
    [ObservableProperty] private decimal _gstPercent;
    [ObservableProperty] private decimal _rateWithGst;   // = taxableRate * (1 + gst%)
    [ObservableProperty] private decimal _retailRate;    // MRP OUT — selling price
    [ObservableProperty] private decimal _wholesaleRate;
    [ObservableProperty] private decimal _creditRate;
    [ObservableProperty] private decimal _marginPercent;
    [ObservableProperty] private decimal _totalTaxable;  // taxableRate * qty
    [ObservableProperty] private decimal _totalAmount;   // rateWithGst * qty
}
