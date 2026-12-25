using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;

namespace POS.Client.ViewModels.StockReduction;

/// <summary>One product line of the stock reduction entry; only the quantity is editable.</summary>
public partial class StockReductionLine : ObservableObject
{
    private readonly Product _product;

    [ObservableProperty] private decimal _qty = 1;

    /// <summary>Available stock at the chosen location; null until the server has answered.</summary>
    [ObservableProperty] private decimal? _available;

    public StockReductionLine(Product product) => _product = product;

    public string ProductId => _product.Id;
    public string Name => _product.Name;
    public string Barcode => _product.Barcode;
    public string Unit => _product.Unit;

    public decimal? After => Available - Qty;
    public bool IsShort => After < 0;

    partial void OnQtyChanged(decimal value) => RaiseAfter();

    partial void OnAvailableChanged(decimal? value) => RaiseAfter();

    private void RaiseAfter()
    {
        OnPropertyChanged(nameof(After));
        OnPropertyChanged(nameof(IsShort));
    }
}
