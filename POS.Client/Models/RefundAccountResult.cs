namespace POS.Client.Models;

/// <summary>
/// Result of the <see cref="Views.Sales.RefundAccountDialog"/> — which Cash &amp; Bank
/// account a sale-return refund (money paid back to the customer) is withdrawn from.
/// </summary>
public class RefundAccountResult
{
    /// <summary>cash | upi | bank | credit (store credit held for the customer)</summary>
    public string  Method      { get; set; } = "cash";
    public string? AccountId   { get; set; }
    public string  AccountName { get; set; } = string.Empty;

    /// <summary>Store credit only — customer the credit belongs to.</summary>
    public string? CustomerName   { get; set; }
    public string? CustomerMobile { get; set; }

    public bool IsCredit => Method == RefundMethods.Credit;
}

public static class RefundMethods
{
    public const string Cash   = "cash";
    public const string Upi    = "upi";
    public const string Bank   = "bank";
    public const string Credit = "credit";
}
