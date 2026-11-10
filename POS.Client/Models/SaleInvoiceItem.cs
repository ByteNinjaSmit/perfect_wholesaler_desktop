using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.Models;

public partial class SaleInvoiceItem : ObservableObject
{
    [ObservableProperty] private int     _no;
    [ObservableProperty] private string  _productId   = string.Empty;
    [ObservableProperty] private string? _batchId;        // null = server FIFO
    [ObservableProperty] private string  _productName = string.Empty;
    [ObservableProperty] private string  _unit        = string.Empty;
    [ObservableProperty] private decimal _qty;
    [ObservableProperty] private decimal _freeQty;
    [ObservableProperty] private decimal _availableQty;
    [ObservableProperty] private decimal _purchaseRate;    // batch cost (for profit display)
    [ObservableProperty] private decimal _wholesaleRate;   // batch wholesale snapshot
    [ObservableProperty] private decimal _retailRate;      // customer-facing rate carried to the buying store (franchise sale)
    [ObservableProperty] private decimal _mrp;
    [ObservableProperty] private decimal _discountPercent;     // extra sale discount % (user entered)
    [ObservableProperty] private decimal _discountAmount;      // extra sale discount amount
    [ObservableProperty] private decimal _mrpDiscountPercent;  // (MRP - RateWithGst) / MRP × 100 — display only
    [ObservableProperty] private decimal _mrpDiscountAmount;   // (TotalMrp - TotalAmount) — rupee saving vs MRP, display only
    [ObservableProperty] private decimal _taxableRate;
    [ObservableProperty] private decimal _gstPercent;
    [ObservableProperty] private decimal _rateWithGst;
    [ObservableProperty] private decimal _totalTaxable;
    [ObservableProperty] private decimal _totalMrp;
    [ObservableProperty] private decimal _totalAmount;
    [ObservableProperty] private decimal _gstAmount;
    [ObservableProperty] private decimal _cgstAmount;
    [ObservableProperty] private decimal _sgstAmount;

    /// <summary>Only true when there's an actual markdown to explain on the printed row.</summary>
    public bool HasMrp => Mrp > RateWithGst;
}
