using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Display labels for the payment-history panel (kept UI-free so they are unit-testable).</summary>
public static class PaymentHistoryLabels
{
    public const string CreditLabel = "Credit";
    public const string HybridPrefix = "Hybrid: ";
    public const string TenderSeparator = " + ";
    public const string NoPaymentsText = "No payment received (full credit)";

    public const string StatusPaid = "Paid";
    public const string StatusPartial = "Partial";
    public const string StatusUnpaid = "Unpaid";

    /// <summary>"cash" -> Cash, "upi" -> UPI, "bank" -> Bank; unknown values are capitalised.</summary>
    public static string Method(string? method)
    {
        if (string.IsNullOrWhiteSpace(method)) return string.Empty;
        return string.Equals(method, FranchiseAccountTypes.Upi, StringComparison.OrdinalIgnoreCase)
            ? "UPI"
            : char.ToUpperInvariant(method[0]) + method[1..].ToLowerInvariant();
    }

    /// <summary>Server payment status (unpaid | partial | paid) or, when absent, derived from the due.</summary>
    public static string Status(string? paymentStatus, decimal due, decimal paid)
    {
        if (string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase)) return StatusPaid;
        if (string.Equals(paymentStatus, "partial", StringComparison.OrdinalIgnoreCase)) return StatusPartial;
        if (string.Equals(paymentStatus, "unpaid", StringComparison.OrdinalIgnoreCase)) return StatusUnpaid;
        return due <= 0m ? StatusPaid : paid > 0m ? StatusPartial : StatusUnpaid;
    }
}

/// <summary>
/// Everything the shared <c>PaymentHistoryPanel</c> shows for ONE bill (franchise sale / purchase): the dated
/// payment legs plus Total / Paid / Due / Status and a tender summary such as "Hybrid: Cash 500.00 + UPI 300.00".
/// </summary>
public sealed class PaymentHistorySummary
{
    public IReadOnlyList<FranchisePaymentLeg> Legs { get; }
    public decimal Total { get; }
    public decimal Paid { get; }
    public decimal Due { get; }
    public string Status { get; }
    public string TenderSummary { get; }

    public bool HasLegs => Legs.Count > 0;
    public bool HasNoLegs => Legs.Count == 0;
    /// <summary>True when the bill was settled with more than one tender (the "Hybrid: ..." summary line).</summary>
    public bool IsHybrid => TenderSummary.StartsWith(PaymentHistoryLabels.HybridPrefix, StringComparison.Ordinal);
    public string NoPaymentsText => PaymentHistoryLabels.NoPaymentsText;

    private PaymentHistorySummary(IReadOnlyList<FranchisePaymentLeg> legs, decimal total, decimal paid, decimal due, string status, string tenders)
    {
        Legs = legs; Total = total; Paid = paid; Due = due; Status = status; TenderSummary = tenders;
    }

    public static PaymentHistorySummary Build(decimal total, decimal paid, string? paymentStatus, IEnumerable<FranchisePaymentLeg>? legs)
    {
        var list = (legs ?? Enumerable.Empty<FranchisePaymentLeg>()).OrderBy(l => l.Date).ToList();
        var due = Math.Max(0m, decimal.Round(total - paid, 2));
        return new PaymentHistorySummary(list, total, paid, due, PaymentHistoryLabels.Status(paymentStatus, due, paid), BuildTenders(list, due));
    }

    /// <summary>One tender -> "Cash 800.00"; several -> "Hybrid: Cash 500.00 + UPI 300.00"; unpaid credit is appended / shown alone.</summary>
    private static string BuildTenders(IReadOnlyList<FranchisePaymentLeg> legs, decimal due)
    {
        var parts = legs
            // A line with no recorded tender (earlier supplier settlement) still needs a name here.
            .GroupBy(l => l.MethodLabel.Length > 0 ? l.MethodLabel : FranchisePaymentLegKinds.SettlementLabel)
            .Select(g => (Label: g.Key, Amount: g.Sum(l => l.Amount)))
            .ToList();
        if (due > 0m) parts.Add((PaymentHistoryLabels.CreditLabel, due));
        if (parts.Count == 0) return string.Empty;

        var text = string.Join(PaymentHistoryLabels.TenderSeparator, parts.Select(p => $"{p.Label} {p.Amount:N2}"));
        return parts.Count > 1 ? PaymentHistoryLabels.HybridPrefix + text : text;
    }
}
