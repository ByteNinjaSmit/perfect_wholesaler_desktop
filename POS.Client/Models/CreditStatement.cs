using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>Display helpers shared by the Credit Statement rows.</summary>
internal static class CreditText
{
    public static string Money(decimal? value) => value?.ToString("N2") ?? CreditStatementConstants.Dash;
    public static string Day(DateTime? value) => value?.ToString("dd/MM/yyyy") ?? CreditStatementConstants.Dash;
    public static string Age(int? days) => days is null ? string.Empty : days == 1 ? "1 day" : $"{days} days";
}

/// <summary>One account in one direction: receivable = they owe us, payable = we owe them.</summary>
public class CreditStatementRow
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("direction")] public string Direction { get; set; } = CreditStatementConstants.Receivable;

    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("partyId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? PartyId { get; set; }

    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string? Mobile { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }

    [JsonPropertyName("storeId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? StoreId { get; set; }

    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    /// <summary>Null where the source has no honest figure.</summary>
    [JsonPropertyName("total")] public decimal? Total { get; set; }
    [JsonPropertyName("settled")] public decimal? Settled { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
    [JsonPropertyName("openItems")] public int? OpenItems { get; set; }

    [JsonPropertyName("oldestDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? OldestDate { get; set; }

    [JsonPropertyName("ageDays")] public int? AgeDays { get; set; }

    [JsonPropertyName("lastPaymentDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastPaymentDate { get; set; }

    [JsonPropertyName("canSettle")] public bool CanSettle { get; set; }
    [JsonPropertyName("viewOnly")] public bool ViewOnly { get; set; }

    // ── Set by the screen (permission + role decide these) ──
    [JsonIgnore] public string TypeLabel { get; set; } = string.Empty;
    [JsonIgnore] public string SettleLabel { get; set; } = CreditStatementConstants.ReceiveLabel;
    [JsonIgnore] public bool CanSettleNow { get; set; }
    [JsonIgnore] public bool CanViewStatement { get; set; }

    [JsonIgnore] public bool IsPayable => Direction == CreditStatementConstants.Payable;
    [JsonIgnore] public bool IsReceivable => !IsPayable;
    [JsonIgnore] public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    [JsonIgnore]
    public string StoreText =>
        !string.IsNullOrWhiteSpace(StoreName) ? StoreName
        : Key.StartsWith(CreditStatementConstants.WarehouseKeyPrefix, StringComparison.Ordinal) ? CreditStatementConstants.WarehouseStore
        : CreditStatementConstants.CentralStore;
    [JsonIgnore] public string TotalText => CreditText.Money(Total);
    [JsonIgnore] public string SettledText => CreditText.Money(Settled);
    [JsonIgnore] public string OldestText => CreditText.Day(OldestDate);
    [JsonIgnore] public string AgeText => CreditText.Age(AgeDays);
    [JsonIgnore] public string LastPaymentText => CreditText.Day(LastPaymentDate);
}

public class CreditKindTotal
{
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("receivable")] public decimal Receivable { get; set; }
    [JsonPropertyName("payable")] public decimal Payable { get; set; }
    [JsonPropertyName("accounts")] public int Accounts { get; set; }
}

public class CreditAgeBuckets
{
    [JsonPropertyName("d30")] public decimal D30 { get; set; }
    [JsonPropertyName("d60")] public decimal D60 { get; set; }
    [JsonPropertyName("d90")] public decimal D90 { get; set; }
    [JsonPropertyName("over90")] public decimal Over90 { get; set; }
}

public class CreditAgeing
{
    [JsonPropertyName("receivable")] public CreditAgeBuckets Receivable { get; set; } = new();
    [JsonPropertyName("payable")] public CreditAgeBuckets Payable { get; set; } = new();
}

public class CreditStatementSummary
{
    [JsonPropertyName("toReceive")] public decimal ToReceive { get; set; }
    [JsonPropertyName("toPay")] public decimal ToPay { get; set; }
    [JsonPropertyName("net")] public decimal Net { get; set; }
    [JsonPropertyName("receivableAccounts")] public int ReceivableAccounts { get; set; }
    [JsonPropertyName("payableAccounts")] public int PayableAccounts { get; set; }
    [JsonPropertyName("byKind")] public List<CreditKindTotal> ByKind { get; set; } = new();
    [JsonPropertyName("ageing")] public CreditAgeing Ageing { get; set; } = new();
}

/// <summary>Response of GET /reports/credit-statement.</summary>
public class CreditStatementResult
{
    [JsonPropertyName("rows")] public List<CreditStatementRow> Rows { get; set; } = new();
    [JsonPropertyName("summary")] public CreditStatementSummary Summary { get; set; } = new();
    [JsonPropertyName("kinds")] public List<string> Kinds { get; set; } = new();
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;
}

/// <summary>One bill / invoice / salary / entry that makes up an account.</summary>
public class CreditAccountItem
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("type")] public string? Type { get; set; }

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? RefNo { get; set; }

    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("total")] public decimal? Total { get; set; }
    [JsonPropertyName("paid")] public decimal? Paid { get; set; }
    [JsonPropertyName("due")] public decimal? Due { get; set; }
    [JsonPropertyName("ageDays")] public int? AgeDays { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }

    [JsonIgnore] public string TypeText => TextHumanizer.Humanize(Type);
    [JsonIgnore] public string StatusText => TextHumanizer.Humanize(Status);
    [JsonIgnore] public bool HasDue => Due > CreditStatementConstants.MoneyEpsilon;
    [JsonIgnore] public string DateText => CreditText.Day(Date);
    [JsonIgnore] public string TotalText => CreditText.Money(Total);
    [JsonIgnore] public string PaidText => CreditText.Money(Paid);
    [JsonIgnore] public string DueText => CreditText.Money(Due);
}

/// <summary>One movement of money against a credit, from the Cash &amp; Bank ledger.</summary>
public class CreditHistoryRow
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("flow")] public string Flow { get; set; } = CreditStatementConstants.FlowIn;
    [JsonPropertyName("name")] public string? Name { get; set; }

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? RefNo { get; set; }

    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("method")] public string? Method { get; set; }

    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; set; }

    /// <summary>Empty for a store user's payments to head office (those accounts are not theirs).</summary>
    [JsonPropertyName("accountName")] public string? AccountName { get; set; }
    [JsonPropertyName("accountType")] public string? AccountType { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("receivedBy")] public string? ReceivedBy { get; set; }

    [JsonIgnore] public string TypeLabel { get; set; } = string.Empty;
    [JsonIgnore] public bool IsOut => Flow == CreditStatementConstants.FlowOut;
    [JsonIgnore] public string FlowText => IsOut ? "Out" : "In";
    [JsonIgnore] public string DateText => CreditText.Day(Date);
    [JsonIgnore] public string MethodText => PaymentHistoryLabels.Method(Method);
    [JsonIgnore] public string AccountText => string.IsNullOrWhiteSpace(AccountName) ? CreditStatementConstants.Dash : AccountName;
}

/// <summary>Money in / out of one Cash &amp; Bank account over the History period.</summary>
public class CreditAccountFlow
{
    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AccountId { get; set; } = string.Empty;

    [JsonPropertyName("accountName")] public string AccountName { get; set; } = string.Empty;
    [JsonPropertyName("accountType")] public string? AccountType { get; set; }
    [JsonPropertyName("moneyIn")] public decimal MoneyIn { get; set; }
    [JsonPropertyName("moneyOut")] public decimal MoneyOut { get; set; }
}

public class CreditHistorySummary
{
    [JsonPropertyName("moneyIn")] public decimal MoneyIn { get; set; }
    [JsonPropertyName("moneyOut")] public decimal MoneyOut { get; set; }
    [JsonPropertyName("net")] public decimal Net { get; set; }
    [JsonPropertyName("entries")] public int Entries { get; set; }
    [JsonPropertyName("byAccount")] public List<CreditAccountFlow> ByAccount { get; set; } = new();
}

/// <summary>Response of GET /reports/credit-statement/history.</summary>
public class CreditHistoryResult
{
    [JsonPropertyName("rows")] public List<CreditHistoryRow> Rows { get; set; } = new();
    [JsonPropertyName("summary")] public CreditHistorySummary Summary { get; set; } = new();
    [JsonPropertyName("page")] public int Page { get; set; } = 1;
    [JsonPropertyName("limit")] public int Limit { get; set; }
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; } = 1;
}

/// <summary>Response of GET /reports/credit-statement/accounts/:kind/:id.</summary>
public class CreditAccountDetail
{
    [JsonPropertyName("account")] public CreditStatementRow Account { get; set; } = new();
    [JsonPropertyName("items")] public List<CreditAccountItem> Items { get; set; } = new();
    [JsonPropertyName("payments")] public List<CreditHistoryRow> Payments { get; set; } = new();
}

/// <summary>Response of POST /reports/credit-statement/customers/:key/receive.</summary>
public class CreditReceiveResult
{
    [JsonPropertyName("received")] public decimal Received { get; set; }
    [JsonPropertyName("outstandingBefore")] public decimal OutstandingBefore { get; set; }
    [JsonPropertyName("outstandingAfter")] public decimal OutstandingAfter { get; set; }
}
