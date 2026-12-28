using System.Globalization;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ── Change Bill Payments (/payment-corrections) ─────────────────────────────

/// <summary>A document type the user may correct (GET /payment-corrections/types).</summary>
public class CorrectionType
{
    [JsonPropertyName("value")] public string Value { get; set; } = string.Empty;
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
}

/// <summary>One bill row of GET /payment-corrections/bills.</summary>
public class CorrectionBill
{
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("typeLabel")] public string TypeLabel { get; set; } = string.Empty;
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? BillDate { get; set; }

    [JsonPropertyName("partyName")] public string? PartyName { get; set; }
    [JsonPropertyName("partyMobile")] public string? PartyMobile { get; set; }

    [JsonPropertyName("storeId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("direction")] public string Direction { get; set; } = PaymentCorrectionConstants.DirectionIn;
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    [JsonPropertyName("cash")] public decimal Cash { get; set; }
    [JsonPropertyName("online")] public decimal Online { get; set; }
    /// <summary>Paid, but neither cash nor online here (settled with goods, or a later supplier payment).</summary>
    [JsonPropertyName("other")] public decimal Other { get; set; }

    [JsonPropertyName("credit")] public decimal Credit { get; set; }
    [JsonPropertyName("corrected")] public bool Corrected { get; set; }

    public string OtherDisplay => Other > 0m ? $"Other ₹{Other:N2}" : string.Empty;

    public string DateDisplay => BillDate?.ToString("dd-MMM-yyyy", CultureInfo.CurrentCulture) ?? "—";
    public string PartyDisplay => string.IsNullOrWhiteSpace(PartyMobile)
        ? PartyName ?? string.Empty
        : $"{PartyName} ({PartyMobile})".Trim();
}

/// <summary>Money of one group that sits in one account. <c>AccountId</c> null = never booked in Cash &amp; Bank.</summary>
public class CorrectionLeg
{
    [JsonPropertyName("accountId")] public string? AccountId { get; set; }
    [JsonPropertyName("accountName")] public string? AccountName { get; set; }
    [JsonPropertyName("accountType")] public string AccountType { get; set; } = CashEnums.AccountCash;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

/// <summary>Money paid with the bill itself, or one later settlement.</summary>
public class CorrectionGroup
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    [JsonPropertyName("receivedBy")]
    [JsonConverter(typeof(UserRefConverter))]
    public UserRef? ReceivedBy { get; set; }

    [JsonPropertyName("legs")] public List<CorrectionLeg> Legs { get; set; } = new();
}

/// <summary>A receipt taken elsewhere: shown, never editable from this bill.</summary>
public class CorrectionLockedReceipt
{
    [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    /// <summary>cash / upi / bank; null when no account money is known for it.</summary>
    [JsonPropertyName("accountType")] public string? AccountType { get; set; }

    public string DateDisplay => Date?.ToString("dd-MMM-yyyy", CultureInfo.CurrentCulture) ?? string.Empty;
}

/// <summary>GET /payment-corrections/bills/:type/:id.</summary>
public class CorrectionBillDetail
{
    [JsonPropertyName("bill")] public CorrectionBill Bill { get; set; } = new();
    [JsonPropertyName("groups")] public List<CorrectionGroup> Groups { get; set; } = new();
    [JsonPropertyName("locked")] public List<CorrectionLockedReceipt> Locked { get; set; } = new();
    [JsonPropertyName("creditEditable")] public bool CreditEditable { get; set; }
    [JsonPropertyName("creditNote")] public string? CreditNote { get; set; }
    [JsonPropertyName("maxLegsPerGroup")] public int MaxLegsPerGroup { get; set; } = 1;
    [JsonPropertyName("accounts")] public List<Account> Accounts { get; set; } = new();
    [JsonPropertyName("notice")] public string? Notice { get; set; }

    [JsonPropertyName("version")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Version { get; set; } = string.Empty;
}

public class CorrectionSnapshotLeg
{
    [JsonPropertyName("accountName")] public string? AccountName { get; set; }
    [JsonPropertyName("accountType")] public string? AccountType { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

/// <summary>How a bill was paid at one moment (before / after a change).</summary>
public class CorrectionSnapshot
{
    [JsonPropertyName("cash")] public decimal Cash { get; set; }
    [JsonPropertyName("online")] public decimal Online { get; set; }
    [JsonPropertyName("credit")] public decimal Credit { get; set; }
    [JsonPropertyName("legs")] public List<CorrectionSnapshotLeg> Legs { get; set; } = new();

    /// <summary>"Cash in Hand 400.00 + HDFC 50.00 · Credit 10.00".</summary>
    public string Summary
    {
        get
        {
            var paid = Legs.Count > 0
                ? string.Join(" + ", Legs.Select(l => $"{l.AccountName ?? l.AccountType} {l.Amount:N2}"))
                : Cash + Online > 0 ? $"Cash {Cash:N2} + UPI/Bank {Online:N2}" : "Nothing paid";
            return Credit > 0 ? $"{paid} · Credit {Credit:N2}" : paid;
        }
    }
}

/// <summary>One saved change (GET /payment-corrections).</summary>
public class CorrectionHistoryRow
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;

    [JsonPropertyName("createdAt")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("billType")] public string BillType { get; set; } = string.Empty;
    [JsonPropertyName("typeLabel")] public string TypeLabel { get; set; } = string.Empty;

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("billId")] public string BillId { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? BillDate { get; set; }

    [JsonPropertyName("partyName")] public string? PartyName { get; set; }
    [JsonPropertyName("partyMobile")] public string? PartyMobile { get; set; }
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("correctedBy")]
    [JsonConverter(typeof(UserRefConverter))]
    public UserRef? CorrectedBy { get; set; }

    [JsonPropertyName("before")] public CorrectionSnapshot Before { get; set; } = new();
    [JsonPropertyName("after")] public CorrectionSnapshot After { get; set; } = new();

    public string DateDisplay => CreatedAt?.ToString("dd-MMM-yyyy hh:mm tt", CultureInfo.CurrentCulture) ?? "—";
    public string ChangedByName => UserText.Of(CorrectedBy);
}
