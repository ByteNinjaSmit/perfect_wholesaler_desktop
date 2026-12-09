namespace POS.Client.Helpers;

/// <summary>How a bill total is split across the Payment &amp; Save dialog's three tenders.</summary>
public readonly record struct TenderPrefill(decimal Cash, decimal Bank, decimal Credit);

/// <summary>
/// The single rule for the Payment &amp; Save dialog's starting split, shared by the dialog and the
/// billing screen's "Pending Payment" label so the two can never disagree.
/// <list type="bullet">
/// <item>No typed deposit: the whole bill goes to the tender of the bill type (Cash default, UPI → bank,
/// Credit → unpaid on the customer's account). A ticked Credit checkbox also makes the whole bill unpaid.</item>
/// <item>Typed deposit (Warehouse Selling "जमा रक्कम"): the deposit (capped at the bill) is the paid
/// amount — UPI bills put it in the bank tender, every other type in Cash — and the remainder defaults to Credit.
/// A deposit above the bill is change to hand back and never reaches the tenders.</item>
/// <item>Estimate: nothing is paid or owed.</item>
/// </list>
/// </summary>
public static class PaymentTenderPrefill
{
    private const string UpiBillType      = "UPI";
    private const string CreditBillType   = "Credit";
    private const string EstimateBillType = "Estimate";

    public static TenderPrefill Compute(decimal grandTotal, string? billType, bool isCreditChecked, decimal? deposit)
    {
        var total = Math.Max(0m, Math.Round(grandTotal, 2));
        if (Is(billType, EstimateBillType)) return new TenderPrefill(0m, 0m, 0m);

        bool creditBill = isCreditChecked || Is(billType, CreditBillType);
        decimal paid = deposit.HasValue
            ? Math.Min(Math.Max(0m, Math.Round(deposit.Value, 2)), total)
            : (creditBill ? 0m : total);

        decimal credit = total - paid;
        return Is(billType, UpiBillType)
            ? new TenderPrefill(0m, paid, credit)
            : new TenderPrefill(paid, 0m, credit);
    }

    /// <summary>Change to hand back: the deposit above the bill total, never negative.</summary>
    public static decimal Change(decimal deposit, decimal grandTotal) => Math.Max(0m, deposit - grandTotal);

    private static bool Is(string? value, string expected)
        => string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
}
