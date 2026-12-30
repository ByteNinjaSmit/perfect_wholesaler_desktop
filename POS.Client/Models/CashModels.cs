using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ── Cash & Bank ─────────────────────────────────────────────────────────────

// GET /cash-bank/summary
public class CashBankSummary
{
    [JsonPropertyName("totalCash")] public decimal TotalCash { get; set; }
    [JsonPropertyName("totalBank")] public decimal TotalBank { get; set; }
    [JsonPropertyName("totalUpi")] public decimal TotalUpi { get; set; }
    [JsonPropertyName("totalBalance")] public decimal TotalBalance { get; set; }
    [JsonPropertyName("accountCount")] public int AccountCount { get; set; }
}

// One immutable statement line (GET /cash-bank/accounts/:id/statement → data[]).
public class AccountTransaction
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("typeLabel")] public string? TypeLabel { get; set; }
    [JsonPropertyName("txnNo")] public string TxnNo { get; set; } = string.Empty;
    [JsonPropertyName("party")] public string Party { get; set; } = string.Empty;
    [JsonPropertyName("mode")] public string Mode { get; set; } = string.Empty;
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    [JsonPropertyName("received")] public decimal Received { get; set; }
    [JsonPropertyName("balanceAfter")] public decimal BalanceAfter { get; set; }
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;

    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string TypeDisplay => string.IsNullOrEmpty(TypeLabel) ? CashEnums.SourceLabel(Source) : TypeLabel!;
}

public class StatementTotals
{
    [JsonPropertyName("totalPaid")] public decimal TotalPaid { get; set; }
    [JsonPropertyName("totalReceived")] public decimal TotalReceived { get; set; }
}

// GET /cash-bank/accounts/:id/statement (whole payload).
public class AccountStatementResponse
{
    [JsonPropertyName("account")] public Account? Account { get; set; }
    [JsonPropertyName("data")] public List<AccountTransaction> Data { get; set; } = new();
    [JsonPropertyName("totals")] public StatementTotals Totals { get; set; } = new();
    [JsonPropertyName("page")] public int Page { get; set; }
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; }
    [JsonPropertyName("hasNext")] public bool HasNext { get; set; }
    [JsonPropertyName("hasPrev")] public bool HasPrev { get; set; }
}

// ── Cash Tally (cash-sessions) ──────────────────────────────────────────────

// Indian denomination breakdown. `coins` = total ₹ value of all coins.
public class Denomination
{
    [JsonPropertyName("notes500")] public int Notes500 { get; set; }
    [JsonPropertyName("notes200")] public int Notes200 { get; set; }
    [JsonPropertyName("notes100")] public int Notes100 { get; set; }
    [JsonPropertyName("notes50")] public int Notes50 { get; set; }
    [JsonPropertyName("notes20")] public int Notes20 { get; set; }
    [JsonPropertyName("notes10")] public int Notes10 { get; set; }
    [JsonPropertyName("coins")] public decimal Coins { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }

    public decimal ComputeTotal() =>
        500m * Notes500 + 200m * Notes200 + 100m * Notes100
        + 50m * Notes50 + 20m * Notes20 + 10m * Notes10 + Coins;
}

// Trimmed linked-account snapshot returned with a session / preview.
public class LinkedAccount
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("currentBalance")] public decimal CurrentBalance { get; set; }
    [JsonPropertyName("isSystem")] public bool IsSystem { get; set; }
}

public class CashSessionSummary
{
    [JsonPropertyName("cashSales")] public decimal CashSales { get; set; }
    [JsonPropertyName("cashReceived")] public decimal CashReceived { get; set; }
    [JsonPropertyName("cashExpenses")] public decimal CashExpenses { get; set; }
    [JsonPropertyName("cashGiven")] public decimal CashGiven { get; set; }
    [JsonPropertyName("onlineToCashIn")] public decimal OnlineToCashIn { get; set; }
    [JsonPropertyName("cashToOnlineIn")] public decimal CashToOnlineIn { get; set; }
    [JsonPropertyName("salaryPaid")] public decimal SalaryPaid { get; set; }

    // The same sums the server makes "expected closing cash" from.
    [JsonIgnore] public decimal TotalIn => CashSales + CashReceived + CashToOnlineIn;
    [JsonIgnore] public decimal TotalOut => CashExpenses + CashGiven + OnlineToCashIn + SalaryPaid;
}

// GET /cash-sessions, /cash-sessions/active, etc.
public class CashSession
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("accountId")] public string? AccountId { get; set; }
    [JsonPropertyName("linkedAccount")] public LinkedAccount? LinkedAccount { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("sessionDate")] public DateTime? SessionDate { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("openingCash")] public decimal OpeningCash { get; set; }
    [JsonPropertyName("openingBookBalance")] public decimal OpeningBookBalance { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("openedAt")] public DateTime? OpenedAt { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UserRefConverter))] [JsonPropertyName("openedBy")] public UserRef? OpenedBy { get; set; }
    [JsonPropertyName("openingDenomination")] public Denomination? OpeningDenomination { get; set; }
    [JsonPropertyName("closingDenomination")] public Denomination? ClosingDenomination { get; set; }
    [JsonPropertyName("actualClosingCash")] public decimal ActualClosingCash { get; set; }
    [JsonPropertyName("expectedClosingCash")] public decimal ExpectedClosingCash { get; set; }
    [JsonPropertyName("difference")] public decimal Difference { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("closedAt")] public DateTime? ClosedAt { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UserRefConverter))] [JsonPropertyName("closedBy")] public UserRef? ClosedBy { get; set; }
    [JsonPropertyName("summary")] public CashSessionSummary? Summary { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    // Sent by the list. Older servers send neither cash figure.
    [JsonPropertyName("cashIn")] public decimal? CashIn { get; set; }
    [JsonPropertyName("cashOut")] public decimal? CashOut { get; set; }
    /// <summary>The live figures of this open session could not be worked out.</summary>
    [JsonPropertyName("expectedUnavailable")] public bool ExpectedUnavailable { get; set; }

    public bool IsOpen => Status == CashEnums.SessionOpen;
    public string StoreName => Store?.Name ?? "All / Central";
    public string StatusLabel => IsOpen ? "Open" : "Closed";
    public string StatusColor => IsOpen ? "#1B7A33" : "#455A64";
    public string SessionDateDisplay => SessionDate?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string OpenedAtDisplay => OpenedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string ClosedAtDisplay => ClosedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string OpenedByName => OpenedBy?.Display ?? "—";
    public string ClosedByName => ClosedBy?.Display ?? "—";
    // Null = not known. A closed session of an older server carries its figures in the stored summary;
    // an open one has only zeros stored there.
    public decimal? CashInValue => CashIn ?? (IsOpen ? null : Summary?.TotalIn);
    public decimal? CashOutValue => CashOut ?? (IsOpen ? null : Summary?.TotalOut);
    public decimal? ExpectedValue => ExpectedUnavailable ? null : ExpectedClosingCash;

    // An open session has no tally result yet — don't imply "Tallied".
    public string DifferenceLabel => IsOpen ? SessionMoney.Blank : SessionMoney.Tally(Difference);
    public string DifferenceColor => IsOpen
        ? "#888888"
        : (Difference == 0 ? "#1B7A33" : (Difference > 0 ? "#1565C0" : "#C62828"));

    public string LinkedAccountName => LinkedAccount?.Name ?? "Cash in Hand";

    // Grid columns.
    public string OpeningDisplay => SessionMoney.Compact(OpeningCash);
    public string CashInDisplay => SessionMoney.Compact(CashInValue);
    public string CashOutDisplay => SessionMoney.Compact(CashOutValue);
    public string ExpectedDisplay => SessionMoney.Compact(ExpectedValue);
    public string CountedDisplay => IsOpen ? SessionMoney.Blank : SessionMoney.Compact(ActualClosingCash);
    public string OpenedShort => TimeAndName(OpenedAt, OpenedByName);
    public string ClosedShort => IsOpen ? SessionMoney.Blank : TimeAndName(ClosedAt, ClosedByName);

    // The date is repeated only when it is not the day of the session.
    private string TimeAndName(DateTime? at, string name)
    {
        if (at?.ToLocalTime() is not { } time) return name;
        var sameDay = time.Date == SessionDate?.ToLocalTime().Date;
        return $"{time.ToString(sameDay ? "hh:mm tt" : "dd-MMM hh:mm tt")}\n{name}";
    }
}

// GET /cash-sessions/:id/preview
public class SessionPreview
{
    [JsonPropertyName("session")] public CashSession? Session { get; set; }
    [JsonPropertyName("movements")] public CashSessionSummary? Movements { get; set; }
    [JsonPropertyName("expectedClosingCash")] public decimal ExpectedClosingCash { get; set; }
    [JsonPropertyName("linkedAccount")] public LinkedAccount? LinkedAccount { get; set; }
    [JsonPropertyName("bookBalance")] public decimal BookBalance { get; set; }
}

// ── Cash ↔ Online Exchanges ─────────────────────────────────────────────────

// GET /cash-exchanges → data[]
public class CashExchange
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("direction")] public string Direction { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("partyName")] public string PartyName { get; set; } = string.Empty;
    [JsonPropertyName("partyMobile")] public string PartyMobile { get; set; } = string.Empty;
    [JsonPropertyName("onlineMode")] public string OnlineMode { get; set; } = string.Empty;
    [JsonPropertyName("onlineRef")] public string OnlineRef { get; set; } = string.Empty;
    [JsonPropertyName("onlineAccount")] public string OnlineAccount { get; set; } = string.Empty;
    [JsonPropertyName("onlineBank")] public string OnlineBank { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("exchangeDate")] public DateTime? ExchangeDate { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = CashEnums.ExchangeCompleted;
    [JsonPropertyName("cashAccountId")] public PopulatedRef? CashAccount { get; set; }
    [JsonPropertyName("onlineAccountId")] public PopulatedRef? OnlineAccountRef { get; set; }
    [JsonPropertyName("cancelReason")] public string? CancelReason { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("cancelledAt")] public DateTime? CancelledAt { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UserRefConverter))] [JsonPropertyName("createdBy")] public UserRef? CreatedBy { get; set; }

    public bool IsCancelled => Status == CashEnums.ExchangeCancelled;
    public string StatusLabel => IsCancelled ? "Cancelled" : "Completed";
    public string StatusColor => IsCancelled ? "#C62828" : "#1B7A33";
    public string CashAccountName => NameOrDash(CashAccount?.Name);
    public string OnlineAccountName => NameOrDash(OnlineAccountRef?.Name);
    public string CreatedByName => POS.Client.Helpers.UserText.Of(CreatedBy);

    private static string NameOrDash(string? name) => string.IsNullOrWhiteSpace(name) ? "—" : name;

    public string DirectionLabel => CashEnums.ExchangeDirectionLabel(Direction);
    public string DirectionColor => CashEnums.ExchangeDirectionColor(Direction);
    public string OnlineModeLabel => CashEnums.OnlineModeLabel(OnlineMode);
    public string StoreName => Store?.Name ?? "—";
    public string ExchangeDateDisplay => ExchangeDate?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string PartyDisplay => string.IsNullOrWhiteSpace(PartyMobile) ? PartyName : $"{PartyName} ({PartyMobile})";
}

// GET /cash-exchanges/summary (cancelled ones excluded)
public class ExchangeDirectionTotal
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

public class CashExchangeSummary
{
    [JsonPropertyName("onlineToCash")] public ExchangeDirectionTotal OnlineToCash { get; set; } = new();
    [JsonPropertyName("cashToOnline")] public ExchangeDirectionTotal CashToOnline { get; set; } = new();
    [JsonPropertyName("netCash")] public decimal NetCash { get; set; }
    [JsonPropertyName("netOnline")] public decimal NetOnline { get; set; }
}

// GET /cash-exchanges/accounts
public class CashExchangeAccounts
{
    [JsonPropertyName("cash")] public List<Account> Cash { get; set; } = new();
    [JsonPropertyName("online")] public List<Account> Online { get; set; } = new();
}
