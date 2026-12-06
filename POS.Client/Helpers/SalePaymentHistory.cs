using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>One line of a bill's payment trail (what was paid at billing, left on credit, or received later).</summary>
public sealed record PaymentHistoryEntry(DateTime Date, string Label, decimal Amount, bool IsCredit, bool IsReceipt)
{
    public string DateText => Date.ToString("dd/MM/yyyy");
}

/// <summary>
/// Builds the payment trail of a sale: tender at billing, the part left on credit, then every later
/// receipt with its date — e.g. "06/12 Cash 200 · 06/12 Credit 250 · 07/12 Cash received 250".
/// Shared by the bill viewer, the Credit report and the printed bill so all three tell the same story.
/// </summary>
public static class SalePaymentHistory
{
    private const decimal Epsilon = 0.01m;
    private const string KindSettlement = "settlement";
    private const string MethodCredit = "credit";

    /// <summary>Only bills that were on credit or have a later receipt carry a trail worth showing.</summary>
    public static bool ShouldShow(SaleDetail d)
    {
        if (!string.Equals(d.BillType, "invoice", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(d.Status, "cancelled", StringComparison.OrdinalIgnoreCase)) return false;
        return d.AmountDue > Epsilon
            || d.PaymentSplits.Any(p => IsSettlement(p) || IsCreditLeg(p));
    }

    public static List<PaymentHistoryEntry> Build(SaleDetail d)
    {
        var rows = new List<PaymentHistoryEntry>();
        if (!ShouldShow(d)) return rows;

        var legs = d.PaymentSplits
            .Where(p => p.Amount > Epsilon && !string.Equals(p.Status, "failed", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // At billing: money tendered then (cash / UPI), by method.
        var billLegs = legs.Where(p => !IsSettlement(p) && !IsCreditLeg(p)).ToList();
        foreach (var g in billLegs.GroupBy(p => Method(p)))
            rows.Add(new PaymentHistoryEntry(d.BillDate, $"{Tender(g.Key)} at billing", g.Sum(p => p.Amount), false, false));
        // Single-tender legacy bill with no legs: the paid amount was tendered at billing.
        if (billLegs.Count == 0 && legs.All(p => !IsSettlement(p)) && d.PaidAmount > Epsilon && !legs.Any())
            rows.Add(new PaymentHistoryEntry(d.BillDate, $"{Tender(d.PaymentMethod.ToLowerInvariant())} at billing", d.PaidAmount, false, false));

        // What was left on account when the bill was made.
        var tendered = rows.Sum(r => r.Amount);
        var creditLeft = Math.Round(d.BillTotal - tendered, 2);
        if (creditLeft > Epsilon)
            rows.Add(new PaymentHistoryEntry(d.BillDate, "Left on credit", creditLeft, true, false));

        // Later receipts, oldest first.
        foreach (var p in legs.Where(IsSettlement).OrderBy(p => p.PaidAt ?? d.BillDate))
        {
            var label = $"{Tender(Method(p))} received" + (string.IsNullOrWhiteSpace(p.Note) ? string.Empty : $" ({p.Note.Trim()})");
            rows.Add(new PaymentHistoryEntry(p.PaidAt ?? d.BillDate, label, p.Amount, false, true));
        }
        return rows;
    }

    private static bool IsSettlement(SalePaymentSplit p) =>
        string.Equals(p.Kind, KindSettlement, StringComparison.OrdinalIgnoreCase);

    private static bool IsCreditLeg(SalePaymentSplit p) =>
        string.Equals(p.Method, MethodCredit, StringComparison.OrdinalIgnoreCase);

    private static string Method(SalePaymentSplit p) => (p.Method ?? string.Empty).Trim().ToLowerInvariant();

    private static string Tender(string method) => method switch
    {
        "cash" => "Cash",
        "upi" => "UPI",
        "bank" => "Bank",
        "card" => "Card",
        "" => "Payment",
        _ => char.ToUpperInvariant(method[0]) + method[1..],
    };
}
