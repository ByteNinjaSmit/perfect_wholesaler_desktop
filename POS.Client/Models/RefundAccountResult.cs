namespace POS.Client.Models;

/// <summary>
/// Result of the <see cref="Views.Sales.RefundAccountDialog"/> — which Cash &amp; Bank
/// account a sale-return refund (money paid back to the customer) is withdrawn from.
/// </summary>
public class RefundAccountResult
{
    /// <summary>cash | upi | bank</summary>
    public string  Method      { get; set; } = "cash";
    public string? AccountId   { get; set; }
    public string  AccountName { get; set; } = string.Empty;
}
