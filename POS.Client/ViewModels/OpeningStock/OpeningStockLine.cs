using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.OpeningStock;

/// <summary>One editable product line of the opening stock entry.</summary>
public partial class OpeningStockLine : ObservableObject
{
    private readonly Product _product;
    private bool _prefilling;
    private bool _costEntered;

    [ObservableProperty] private decimal _qty = 1;
    [ObservableProperty] private decimal _purchaseRate;
    [ObservableProperty] private decimal _mrp;
    [ObservableProperty] private decimal _retailRate;
    [ObservableProperty] private decimal _wholesaleRate;

    public OpeningStockLine(Product product, bool isWarehouse)
    {
        _product = product;
        _mrp = product.Mrp;
        _retailRate = product.RetailRate;
        _wholesaleRate = product.WholesaleRate;
        PrefillCost(isWarehouse);
    }

    public string ProductId => _product.Id;
    public string Name => _product.Name;
    public string Barcode => _product.Barcode;
    public string Unit => _product.Unit;
    public decimal Value => Qty * PurchaseRate;

    /// <summary>Re-applies the location's default cost rate, unless the user (or the sheet) gave one.</summary>
    public void PrefillCost(bool isWarehouse)
    {
        if (_costEntered) return;
        _prefilling = true;
        PurchaseRate = OpeningStockRules.CostRateFor(_product, isWarehouse);
        _prefilling = false;
    }

    partial void OnQtyChanged(decimal value) => OnPropertyChanged(nameof(Value));

    partial void OnPurchaseRateChanged(decimal value)
    {
        if (!_prefilling) _costEntered = true;
        OnPropertyChanged(nameof(Value));
    }
}
