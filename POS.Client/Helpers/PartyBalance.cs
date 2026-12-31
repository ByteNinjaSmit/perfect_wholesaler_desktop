namespace POS.Client.Helpers;

/// <summary>Who owes whom on a party account.</summary>
public enum PartyBalanceState
{
    Nil,
    /// <summary>The customer owes us.</summary>
    Receivable,
    /// <summary>We owe the supplier.</summary>
    Payable,
    /// <summary>More was paid than billed.</summary>
    Advance,
}

/// <summary>
/// How a party balance is read and written. The server keeps "positive = owed" for both kinds; the books side is
/// Dr for a customer who owes and Cr for a supplier we owe.
/// </summary>
public static class PartyBalance
{
    public const string Debit = "Dr";
    public const string Credit = "Cr";

    public static PartyBalanceState State(bool supplier, decimal balance)
    {
        var paise = CashTally.ToPaise(balance);
        if (paise == 0) return PartyBalanceState.Nil;
        if (paise < 0) return PartyBalanceState.Advance;
        return supplier ? PartyBalanceState.Payable : PartyBalanceState.Receivable;
    }

    public static string Side(bool supplier, decimal balance)
    {
        var paise = CashTally.ToPaise(balance);
        if (paise == 0) return string.Empty;
        return paise > 0 != supplier ? Debit : Credit;
    }

    /// <summary>"₹ 33,28,748.00 Cr".</summary>
    public static string Text(bool supplier, decimal balance) =>
        $"{SessionMoney.Full(Math.Abs(balance))} {Side(supplier, balance)}".TrimEnd();

    public static string Words(bool supplier, decimal balance) => State(supplier, balance) switch
    {
        PartyBalanceState.Receivable => "Customer owes us",
        PartyBalanceState.Payable => "We owe the supplier",
        PartyBalanceState.Advance => supplier ? "Advance paid to the supplier" : "Advance from the customer",
        _ => "Nothing due",
    };
}
