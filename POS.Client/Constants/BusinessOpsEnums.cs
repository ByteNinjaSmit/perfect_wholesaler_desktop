using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Constants;

/// <summary>
/// Business Operations domain enums + labels (Other Income, Inventory Loss, Stock Audit,
/// Branch Requests). Values MUST match the server (shared/constants/business-ops.ts and
/// modules/branch-requests). Views bind to the <c>*Options</c> lists — no raw strings in UI.
/// </summary>
public static class BusinessOpsEnums
{
    public sealed class Option
    {
        public string? Value { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private static Option Opt(string? value, string label) => new() { Value = value, Label = label };

    private static string Label(IEnumerable<Option> options, string? value) =>
        options.FirstOrDefault(o => o.Value == value)?.Label ?? value ?? string.Empty;

    private static IReadOnlyList<Option> WithAll(string allLabel, IEnumerable<Option> options) =>
        new[] { Opt(null, allLabel) }.Concat(options).ToList();

    // ── Other income ────────────────────────────────────────────────
    public const string IncomeSourceOther = "other";

    public static readonly IReadOnlyList<Option> IncomeSourceOptions = new[]
    {
        Opt("rent", "Rent"),
        Opt("commission", "Commission"),
        Opt("interest", "Interest"),
        Opt("cash_adjustment", "Cash Adjustment"),
        Opt("extra_income", "Extra Income"),
        Opt(IncomeSourceOther, "Other (specify)"),
    };
    public static readonly IReadOnlyList<Option> IncomeSourceFilterOptions = WithAll("All Sources", IncomeSourceOptions);

    public static readonly IReadOnlyList<Option> IncomePaymentModeOptions = new[]
    {
        Opt("cash", "Cash"),
        Opt("upi", "UPI"),
        Opt("bank", "Bank"),
        Opt("card", "Card"),
        Opt("online", "Online"),
    };

    public static string IncomeSourceLabel(string? v) => Label(IncomeSourceOptions, v);
    public static string PaymentModeLabel(string? v) => Label(IncomePaymentModeOptions, v);

    // ── Inventory loss ──────────────────────────────────────────────
    public static readonly IReadOnlyList<Option> LossTypeOptions = new[]
    {
        Opt("damaged", "Damaged"),
        Opt("expired", "Expired"),
        Opt("missing", "Missing"),
        Opt("theft", "Theft"),
        Opt("personal_use", "Personal Use"),
        Opt("adjustment", "Adjustment"),
    };
    public static readonly IReadOnlyList<Option> LossTypeFilterOptions = WithAll("All Types", LossTypeOptions);
    public static string LossTypeLabel(string? v) => Label(LossTypeOptions, v);

    // ── Branch requests ─────────────────────────────────────────────
    public const string RequestPending = "pending";
    public const string RequestApproved = "approved";
    public const string RequestRejected = "rejected";
    public const string RequestFulfilled = "fulfilled";
    public const string RequestCancelled = "cancelled";

    public static readonly IReadOnlyList<Option> RequestStatusOptions = new[]
    {
        Opt(RequestPending, "Pending"),
        Opt(RequestApproved, "Approved"),
        Opt(RequestFulfilled, "Fulfilled"),
        Opt(RequestRejected, "Rejected"),
        Opt(RequestCancelled, "Cancelled"),
    };
    public static readonly IReadOnlyList<Option> RequestStatusFilterOptions = WithAll("All Statuses", RequestStatusOptions);

    public static readonly IReadOnlyList<Option> RequestPriorityOptions = new[]
    {
        Opt("normal", "Normal"),
        Opt("urgent", "Urgent"),
    };

    public static string RequestStatusLabel(string? v) => Label(RequestStatusOptions, v);
    public static string RequestPriorityLabel(string? v) => Label(RequestPriorityOptions, v);

    public static string RequestStatusColor(string? v) => v switch
    {
        RequestPending => "#EF6C00",
        RequestApproved => "#1565C0",
        RequestFulfilled => "#1B7A33",
        RequestRejected => "#C62828",
        RequestCancelled => "#757575",
        _ => "#555555",
    };
}
