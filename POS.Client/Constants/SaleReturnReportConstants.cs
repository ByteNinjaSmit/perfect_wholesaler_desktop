namespace POS.Client.Constants;

/// <summary>
/// Reports ▸ Sale Return Report: endpoint, grid tabs (server <c>view</c> values) and the
/// filter-combo values (server <c>mode</c> / <c>settlementType</c> / <c>status</c>).
/// </summary>
public static class SaleReturnReportConstants
{
    public const string Endpoint = "reports/sale-returns";

    // Grid tabs (server "view").
    public const string ViewAll = "all";
    public const string ViewRefunds = "refunds";
    public const string ViewExchanges = "exchanges";
    public const string ViewStoreCredit = "store_credit";
    public const string ViewExchangeDues = "exchange_dues";

    // Return modes.
    public const string ModeRefund = "refund";
    public const string ModeEvenExchange = "exchange";
    public const string ModeExchangeWithDiff = "exchange_with_diff";

    // Settlement channels.
    public const string SettlementCash = "cash";
    public const string SettlementBank = "bank";
    public const string SettlementWallet = "wallet";
    public const string SettlementAdjustNext = "adjust_next";
    public const string SettlementNone = "none";

    // Statuses (drafts are never reported).
    public const string StatusCompleted = "completed";
    public const string StatusCancelled = "cancelled";

    // Filter-bar labels (the shared bar's Bill Type / Payment combos are re-used).
    public const string ModeFilterLabel = "Mode";
    public const string SettlementFilterLabel = "Settlement";

    public const string Title = "Sale Return Report";

    /// <summary>Rounding tolerance for money comparisons (matches the server's MONEY_EPSILON).</summary>
    public const decimal MoneyEpsilon = 0.01m;

    // Exchange Dues ▸ Receive Payment.
    public const string ReceiveDueTitle = "Receive Exchange Due";
    public const string ReceiveDueNothingOpen = "This exchange due has already been received in full.";
    public const string ReceiveDueNoDue = "This return has no exchange due (udhaar) to receive.";
    public const string ReceiveDueNoBill = "This return is not linked to an original bill, so its due cannot be received here.";

    // Live due settlement status (server settlementStatus).
    public const string SettlementStatusNone = "none";
    public const string SettlementStatusDue = "due";
    public const string SettlementStatusPartlyReceived = "partly_received";
    public const string SettlementStatusSettled = "settled";

    /// <summary>Human label of a due settlement status.</summary>
    public static string SettlementStatusLabel(string status) => status switch
    {
        SettlementStatusDue => "Due",
        SettlementStatusPartlyReceived => "Partly received",
        SettlementStatusSettled => "Settled",
        _ => "—",
    };

    /// <summary>Human label of a return mode.</summary>
    public static string ModeLabel(string mode) => mode switch
    {
        ModeRefund => "Refund",
        ModeEvenExchange => "Even exchange",
        ModeExchangeWithDiff => "Exchange + diff",
        _ => mode,
    };
}
