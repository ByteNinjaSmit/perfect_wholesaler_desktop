namespace POS.Client.Helpers;

/// <summary>The three amount boxes of the Payment &amp; Save dialog.</summary>
public enum PaymentTender { Cash, Bank, Credit }

/// <summary>
/// The single rule for what happens to the other tenders when one amount of the Payment &amp; Save dialog is
/// edited. The three always add up to the bill total.
/// <list type="bullet">
/// <item>Cash or UPI edited: the difference moves to the other paid tender. Credit keeps its amount, and only
/// shrinks when the typed amount leaves no room for it. Credit never grows by itself.</item>
/// <item>Credit edited: the paid tenders give up, or take back, exactly that amount.</item>
/// <item><c>creditTakesRemainder</c> (Credit bill, supplier payment): the unpaid rest belongs on Credit, so a
/// paid tender is filled from Credit and the other paid tender only shrinks when it no longer fits.</item>
/// </list>
/// </summary>
public static class PaymentTenderRebalancer
{
    /// <param name="start">The split before the user began typing in <paramref name="edited"/>, not the split after
    /// the previous key press: half-typed amounts then never leave a trace in the other tenders.</param>
    /// <param name="mainPaidTender">Paid tender that absorbs a Credit edit first (the bill type's own tender).</param>
    public static TenderPrefill Rebalance(
        decimal total, TenderPrefill start, PaymentTender edited, decimal typed,
        bool creditTakesRemainder, PaymentTender mainPaidTender)
    {
        typed = Math.Clamp(typed, 0m, Math.Max(0m, total));
        decimal rest = Math.Max(0m, total) - typed;

        if (edited == PaymentTender.Credit) return SplitPaid(start, rest, typed, mainPaidTender);

        decimal otherPaid, credit;
        if (creditTakesRemainder)
        {
            otherPaid = Math.Min(edited == PaymentTender.Cash ? start.Bank : start.Cash, rest);
            credit = rest - otherPaid;
        }
        else
        {
            credit = Math.Min(start.Credit, rest);
            otherPaid = rest - credit;
        }

        return edited == PaymentTender.Cash
            ? new TenderPrefill(typed, otherPaid, credit)
            : new TenderPrefill(otherPaid, typed, credit);
    }

    private static TenderPrefill SplitPaid(TenderPrefill start, decimal paid, decimal credit, PaymentTender main)
    {
        // A bill moved entirely to the other tender stays there.
        bool bankIsMain = main == PaymentTender.Bank
            ? start.Bank > 0m || start.Cash <= 0m
            : start.Cash <= 0m && start.Bank > 0m;

        decimal kept = Math.Min(bankIsMain ? start.Cash : start.Bank, paid);
        return bankIsMain
            ? new TenderPrefill(kept, paid - kept, credit)
            : new TenderPrefill(paid - kept, kept, credit);
    }
}
