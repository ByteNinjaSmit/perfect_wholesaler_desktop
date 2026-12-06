using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;

namespace POS.Client.Models;

/// <summary>One product on the Sale Refund screen: quantity, refund price, reason and what happens to the goods.</summary>
public partial class SaleRefundLine : ObservableObject
{
    public string ProductId { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;

    [ObservableProperty] private int _no;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Amount))]
    private decimal _qty = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Amount))]
    private decimal _rate;

    [ObservableProperty] private string _reasonCode = SaleRefundEnums.ReasonOther;
    [ObservableProperty] private string _disposition = SaleRefundEnums.DispositionRestock;

    /// <summary>Qty × price: the money refunded for this line.</summary>
    public decimal Amount => decimal.Round(Qty * Rate, 2);

    /// <summary>A reason change picks that reason's usual fate for the goods (still editable per line).</summary>
    partial void OnReasonCodeChanged(string value) => Disposition = SaleRefundEnums.DefaultDisposition(value);
}
