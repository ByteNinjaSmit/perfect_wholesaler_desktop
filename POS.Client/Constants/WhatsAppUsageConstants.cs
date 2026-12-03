using System.Collections.Generic;

namespace POS.Client.Constants;

/// <summary>
/// Server vocabulary of the WhatsApp usage screen (<c>/whatsapp/usage/*</c>,
/// whatsapp-message.constants.ts on the server) and the labels the desktop shows
/// for it. Keep the values in step with the server.
/// </summary>
public static class WhatsAppUsageConstants
{
    // ── Endpoints ─────────────────────────────────────────────
    public const string SummaryPath = "whatsapp/usage/summary";
    public const string MessagesPath = "whatsapp/usage/messages";

    // ── Message types (one per ERP send path) ─────────────────
    public const string TypeSaleReceipt = "sale_receipt";
    public const string TypeSaleReturnReceipt = "sale_return_receipt";
    public const string TypePaymentReminder = "payment_reminder";
    public const string TypePartyStatement = "party_statement";
    public const string TypeStaffDailyClosing = "staff_daily_closing";
    public const string TypeStaffCashSessionClosed = "staff_cash_session_closed";
    public const string TypeStaffReportShare = "staff_report_share";
    public const string TypeStaffCashSessionOpenAlert = "staff_cash_session_open_alert";
    public const string TypeStaffCashSessionOpenList = "staff_cash_session_open_list";

    /// <summary>Template filter choices; empty value = every template.</summary>
    public static readonly IReadOnlyList<(string Label, string Value)> TemplateFilters = new[]
    {
        ("All Templates", ""),
        ("Sale Receipt", TypeSaleReceipt),
        ("Sale Return Credit Note", TypeSaleReturnReceipt),
        ("Payment Reminder", TypePaymentReminder),
        ("Party Statement", TypePartyStatement),
        ("Daily Closing Summary (staff)", TypeStaffDailyClosing),
        ("Cash Session Closed (staff)", TypeStaffCashSessionClosed),
        ("Report Share (staff)", TypeStaffReportShare),
        ("Cash Session Still Open (staff)", TypeStaffCashSessionOpenAlert),
        ("Open Cash Sessions List (staff)", TypeStaffCashSessionOpenList),
    };

    // ── Unified statuses ──────────────────────────────────────
    /// <summary>Accepted by Meta (the billable event). The ERP gets no delivered/read receipts.</summary>
    public const string StatusSent = "sent";
    public const string StatusPending = "pending";
    public const string StatusFailed = "failed";
    public const string StatusSkipped = "skipped";

    /// <summary>Status filter choices; empty value = every status except skipped
    /// (never-sent rows are hidden by the server, so they are not offered here).</summary>
    public static readonly IReadOnlyList<(string Label, string Value)> StatusFilters = new[]
    {
        ("All Status", ""),
        ("Sent", StatusSent),
        ("Pending / Retrying", StatusPending),
        ("Failed", StatusFailed),
    };

    /// <summary>Display label of a status value (unknown values shown as-is).</summary>
    public static string StatusLabel(string? status) => status switch
    {
        StatusSent => "Sent",
        StatusPending => "Pending",
        StatusFailed => "Failed",
        StatusSkipped => "Skipped",
        _ => status ?? string.Empty,
    };

    // ── Layout ────────────────────────────────────────────────
    /// <summary>Tallest bar of the day-wise sparkline, in DIPs.</summary>
    public const double SparklineMaxBarHeight = 56;
    /// <summary>Shortest visible bar for a day that had any message.</summary>
    public const double SparklineMinBarHeight = 2;

    /// <summary>Server-side cap on one messages page (whatsapp-message.constants.ts).</summary>
    public const int MaxMessagesPageSize = 200;
}
