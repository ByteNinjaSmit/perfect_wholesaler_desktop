namespace POS.Client.Models;

public class PaymentSplitResult
{
    public decimal CashAmount        { get; set; }
    public decimal BankAmount        { get; set; }
    /// <summary>Unpaid portion carried on the customer's account (credit sale).</summary>
    public decimal CreditAmount      { get; set; }
    public string  CashAccountName   { get; set; } = "Cash in Hand";
    public string  BankAccountName   { get; set; } = "Saving Bank Account";
    /// <summary>Selected cash account id (null → server uses store cash drawer).</summary>
    public string? CashAccountId     { get; set; }
    /// <summary>Selected UPI / bank account id (null → server auto-routes).</summary>
    public string? BankAccountId     { get; set; }
    /// <summary>Type of the selected UPI / bank account: "upi" | "bank" (null when none picked).</summary>
    public string? BankAccountType   { get; set; }
    public string  PrintTemplateName { get; set; } = string.Empty;
    public int     PrintCount        { get; set; } = 1;
}
