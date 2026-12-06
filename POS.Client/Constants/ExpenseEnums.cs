using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Constants;

/// <summary>
/// Expense (payable-account) domain enums + display labels. Values MUST match
/// the server (modules/expenses/expense.constants.ts). UI binds to the
/// <c>*Options</c> lists so no enum strings are hardcoded in views.
/// </summary>
public static class ExpenseEnums
{
    public sealed class Option
    {
        public string? Value { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private static Option Opt(string? value, string label) => new() { Value = value, Label = label };

    // ── Settlement types ────────────────────────────────────────────
    public const string SettlementCash = "cash";
    public const string SettlementBank = "bank";
    public const string SettlementUpi = "upi";
    public const string SettlementCheque = "cheque";
    public const string SettlementExchange = "exchange";
    /// <summary>Vendor paid back part of its credit (money IN). Not offered in the Settle dialog.</summary>
    public const string SettlementRefund = "refund";

    /// <summary>
    /// UI-only choice: money through a Cash &amp; Bank account (the account decides whether it is saved
    /// as "cash" or "bank"). Never sent to the server.
    /// </summary>
    public const string SettlementCashBank = "cash_bank";

    /// <summary>The two ways to settle in the Settle dialog.</summary>
    public static readonly IReadOnlyList<Option> SettlementTypeOptions = new[]
    {
        Opt(SettlementCashBank, "Cash & Bank"),
        Opt("exchange", "Exchange (Goods)"),
    };

    /// <summary>A vendor refund is always money in to a Cash &amp; Bank account.</summary>
    public static readonly IReadOnlyList<Option> RefundMethodOptions = new[]
    {
        Opt(SettlementCashBank, "Cash & Bank"),
    };

    /// <summary>Every type that can appear on a record (older settlements also used UPI / cheque).</summary>
    private static readonly IReadOnlyList<Option> AllSettlementTypes = new[]
    {
        Opt("cash", "Cash"),
        Opt("bank", "Bank"),
        Opt("upi", "UPI"),
        Opt("cheque", "Cheque"),
        Opt("exchange", "Exchange (Goods)"),
    };

    public static readonly IReadOnlyList<Option> SettlementTypeFilterOptions =
        new[] { Opt(null, "All Types") }.Concat(AllSettlementTypes)
            .Append(Opt(SettlementRefund, "Refund Received")).ToList();

    // ── Common expense categories (editable suggestions for the account form) ──
    public static readonly IReadOnlyList<string> CommonCategories = new[]
    {
        "Shop Rent", "Warehouse Rent", "Electricity", "Water Supply", "Internet",
        "Telephone", "Tea & Refreshments", "Cleaning & Housekeeping", "Security",
        "Courier & Postage", "Freight & Transport", "Fuel & Petrol", "Repairs & Maintenance",
        "Office Supplies", "Marketing & Advertising", "Professional Fees", "Bank Charges",
        "Labour", "Salary & Wages", "Miscellaneous",
    };

    // ── Account status ──────────────────────────────────────────────
    public const string StatusNoDue = "no_due";
    public const string StatusPartialDue = "partial_due";
    public const string StatusOutstanding = "outstanding";

    public static readonly IReadOnlyList<Option> AccountStatusFilterOptions = new[]
    {
        Opt(null, "All Status"),
        Opt("outstanding", "Fully Due"),
        Opt("partial_due", "Partial Due"),
        Opt("no_due", "No Due"),
    };

    // ── Entry status ────────────────────────────────────────────────
    public const string EntryUnpaid = "unpaid";
    public const string EntryPartiallyPaid = "partially_paid";
    public const string EntryPaid = "paid";

    // ── Label / colour resolvers ────────────────────────────────────
    public static string SettlementTypeLabel(string value) =>
        value == SettlementRefund ? "Refund Received"
        : AllSettlementTypes.FirstOrDefault(o => o.Value == value)?.Label ?? value;

    public static string SettlementTypeColor(string value) => value switch
    {
        SettlementCash => "#1B7A33",
        SettlementBank => "#1565C0",
        SettlementUpi => "#6A1B9A",
        SettlementCheque => "#00838F",
        SettlementExchange => "#EF6C00",
        SettlementRefund => "#1565C0",
        _ => "#555555",
    };

    public static string AccountStatusLabel(string value) => value switch
    {
        StatusNoDue => "No Due",
        StatusPartialDue => "Partial Due",
        StatusOutstanding => "Fully Due",
        _ => value,
    };

    public static string AccountStatusColor(string value) => value switch
    {
        StatusNoDue => "#1B7A33",
        StatusPartialDue => "#EF6C00",
        StatusOutstanding => "#C62828",
        _ => "#555555",
    };

    public static string EntryStatusLabel(string value) => value switch
    {
        EntryUnpaid => "Unpaid",
        EntryPartiallyPaid => "Partially Paid",
        EntryPaid => "Paid",
        _ => value,
    };

    public static string EntryStatusColor(string value) => value switch
    {
        EntryUnpaid => "#C62828",
        EntryPartiallyPaid => "#EF6C00",
        EntryPaid => "#1B7A33",
        _ => "#555555",
    };
}
