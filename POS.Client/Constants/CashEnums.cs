using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Constants;

/// <summary>
/// Cash Management domain enums + display labels. Values MUST match the server
/// (modules/cash-bank, cash-sessions, cash-exchanges). UI binds to the
/// <c>*Options</c> lists so no enum strings are hardcoded in views/viewmodels.
/// </summary>
public static class CashEnums
{
    public sealed class Option
    {
        public string? Value { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private static Option Opt(string? value, string label) => new() { Value = value, Label = label };

    // ── Account type (cash-bank) ────────────────────────────────────
    public const string AccountCash = "cash";
    public const string AccountBank = "bank";
    public const string AccountUpi = "upi";

    public static readonly IReadOnlyList<Option> AccountTypeOptions = new[]
    {
        Opt("cash", "Cash"),
        Opt("bank", "Bank"),
        Opt("upi", "UPI"),
    };

    // ── Account owner (cash-bank): a store, the warehouse or central ──
    public const string OwnerCentral = "central";
    public const string OwnerWarehouse = "warehouse";
    public const string OwnerCentralLabel = "Central (Head Office)";
    public const string OwnerWarehouseLabel = "Warehouse";
    public const string OwnerAllLabel = "All (Stores + Central)";
    public const string OwnerPrivacyHint = "Only head office users can see this account. Stores cannot.";
    public const string SharingLabel = "Stores that also use this account";
    public const string SharingHint = "Only head office and the ticked stores can use this account.";
    public const string UnnamedStoreLabel = "Store";
    public const string HeadOfficeDrawerLabel = "Head office and warehouse also use this cash drawer";
    public const string HeadOfficeDrawerHint = "Head office cash in this drawer is counted in this store's Cash Tally.";
    public const string HeadOfficeOnlyMessage = "Only head office can change this account.";

    // ── Money movement direction (adjust) ───────────────────────────
    public const string DirectionIn = "in";
    public const string DirectionOut = "out";

    // ── Payment channel (statement mode / adjust mode) ──────────────
    public static readonly IReadOnlyList<Option> PaymentChannelOptions = new[]
    {
        Opt("cash", "Cash"),
        Opt("upi", "UPI"),
        Opt("bank", "Bank"),
        Opt("card", "Card"),
        Opt("cheque", "Cheque"),
    };

    // ── Exchange direction (cash-exchanges) ─────────────────────────
    public const string ExchangeOnlineToCash = "online_to_cash";
    public const string ExchangeCashToOnline = "cash_to_online";

    public static readonly IReadOnlyList<Option> ExchangeDirectionOptions = new[]
    {
        Opt("online_to_cash", "Online → Cash"),
        Opt("cash_to_online", "Cash → Online"),
    };

    public static readonly IReadOnlyList<Option> ExchangeDirectionFilterOptions =
        new[] { Opt(null, "All Directions") }.Concat(ExchangeDirectionOptions).ToList();

    // ── Online mode (exchange online leg) ───────────────────────────
    public static readonly IReadOnlyList<Option> OnlineModeOptions = new[]
    {
        Opt("upi", "UPI"),
        Opt("bank", "Bank"),
        Opt("card", "Card"),
        Opt("online", "Online"),
    };

    // ── Exchange status ─────────────────────────────────────────────
    public const string ExchangeCompleted = "completed";
    public const string ExchangeCancelled = "cancelled";

    public static readonly IReadOnlyList<Option> ExchangeStatusFilterOptions = new[]
    {
        Opt(null, "All"),
        Opt(ExchangeCompleted, "Completed"),
        Opt(ExchangeCancelled, "Cancelled"),
    };

    /// <summary>Online mode of an exchange, taken from the type of the online account.</summary>
    public static string OnlineModeFor(string accountType) => accountType == AccountBank ? AccountBank : AccountUpi;

    // ── Session status (cash-sessions) ──────────────────────────────
    public const string SessionOpen = "open";
    public const string SessionClosed = "closed";

    public static readonly IReadOnlyList<Option> SessionStatusFilterOptions = new[]
    {
        Opt(null, "All"),
        Opt("open", "Open"),
        Opt("closed", "Closed"),
    };

    // ── Session close policy ─────────────────────────────────────────
    // A store-scoped user may only close a session opened *today* after this
    // IST hour (mirrors the server guard). Super admin has no time restriction.
    public const int SessionCloseCutoffHourIst = 19; // 7:00 PM IST
    public const string IndiaTimeZoneId = "India Standard Time";

    // Server 409 code: counted opening cash differs from the book balance; resend with acknowledgeVariance.
    public const string OpeningVarianceCode = "CASH_SESSION_OPENING_VARIANCE";

    // Server 409 code on close: counted cash differs from the expected cash (details: expected).
    public const string SessionNotTalliedCode = "CASH_SESSION_NOT_TALLIED";

    // Server 404 code for a session that does not exist in the caller's store.
    public const string SessionNotFoundCode = "CASH_SESSION_NOT_FOUND";

    public const string SessionTalliedHint = "Cash tallies. You can close the session.";
    public const string SessionNotTalliedHint =
        "The session can be closed only when the counted cash equals the expected cash. Re-count the drawer. " +
        "If cash is really short or extra, record the missing expense / receipt, or use Record adjustment, then Refresh.";

    // "7:00 PM" — derived from the cutoff hour so nothing is hardcoded twice.
    public static string SessionCloseCutoffLabel()
    {
        var h = SessionCloseCutoffHourIst;
        var h12 = h % 12 == 0 ? 12 : h % 12;
        var ampm = h >= 12 ? "PM" : "AM";
        return $"{h12}:00 {ampm}";
    }

    public static string SessionCloseBeforeCutoffMessage =>
        $"Closing allowed only after {SessionCloseCutoffLabel()} IST.";

    // Transaction-source labels for the statement "Type" column.
    private static readonly IReadOnlyDictionary<string, string> SourceLabels = new Dictionary<string, string>
    {
        ["opening"] = "Opening Balance",
        ["sale"] = "Sales Invoices",
        ["sale_return"] = "Sales Return",
        ["purchase"] = "Purchase Invoices",
        ["purchase_return"] = "Purchase Return",
        ["expense"] = "Expense",
        ["salary"] = "Salary",
        ["payment_in"] = "Payment In",
        ["payment_out"] = "Payment Out",
        ["adjustment"] = "Adjustment",
        ["transfer_in"] = "Transfer In",
        ["transfer_out"] = "Transfer Out",
        ["other_income"] = "Other Income",
    };

    // ── Label resolvers ─────────────────────────────────────────────
    public static string AccountTypeLabel(string value) => Label(AccountTypeOptions, value);
    public static string ExchangeDirectionLabel(string value) => Label(ExchangeDirectionOptions, value);
    public static string OnlineModeLabel(string value) => Label(OnlineModeOptions, value);
    public static string SourceLabel(string value) =>
        SourceLabels.TryGetValue(value ?? string.Empty, out var l) ? l : value ?? string.Empty;

    public static string AccountTypeColor(string value) => value switch
    {
        AccountCash => "#1B7A33",
        AccountBank => "#1565C0",
        AccountUpi => "#6A1B9A",
        _ => "#555555",
    };

    public static string ExchangeDirectionColor(string value) => value switch
    {
        ExchangeOnlineToCash => "#1565C0",
        ExchangeCashToOnline => "#1B7A33",
        _ => "#555555",
    };

    private static string Label(IReadOnlyList<Option> opts, string value) =>
        opts.FirstOrDefault(o => o.Value == value)?.Label ?? value;
}
