namespace POS.Client.Models;

public class PaymentSplitResult
{
    public decimal CashAmount        { get; set; }
    public decimal BankAmount        { get; set; }
    public string  CashAccountName   { get; set; } = "Cash in Hand";
    public string  BankAccountName   { get; set; } = "Saving Bank Account";
    public string  PrintTemplateName { get; set; } = string.Empty;
    public int     PrintCount        { get; set; } = 1;
}
