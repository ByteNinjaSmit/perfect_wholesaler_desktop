using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>Party block of a statement (GET /ledger/parties/:partyId/statement).</summary>
public class PartyStatementParty
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")]    public string Type { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("gstin")]   public string Gstin { get; set; } = string.Empty;
    [JsonPropertyName("address")] public string Address { get; set; } = string.Empty;
}

/// <summary>One ledger line. Balance = previous + debit - credit.</summary>
public class PartyStatementRow
{
    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime Date { get; set; }

    [JsonPropertyName("type")]        public string Type { get; set; } = string.Empty;
    [JsonPropertyName("refNo")]       public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("particulars")] public string Particulars { get; set; } = string.Empty;
    [JsonPropertyName("debit")]       public decimal Debit { get; set; }
    [JsonPropertyName("credit")]      public decimal Credit { get; set; }
    [JsonPropertyName("balance")]     public decimal Balance { get; set; }

    // Additive payment detail (payment / advance / settlement / return rows; absent on older servers).
    [JsonPropertyName("method")]      public string Method { get; set; } = string.Empty;
    [JsonPropertyName("accountName")] public string AccountName { get; set; } = string.Empty;
    [JsonPropertyName("paidBy")]      public string PaidBy { get; set; } = string.Empty;

    /// <summary>Bill rows: the part paid at billing time, and how.</summary>
    [JsonPropertyName("paidAtBilling")]       public decimal? PaidAtBilling { get; set; }
    [JsonPropertyName("paidAtBillingMethod")] public string PaidAtBillingMethod { get; set; } = string.Empty;

    /// <summary>Payment rows: the tender; bill rows: "Cash 400.00" style paid-at-billing summary.</summary>
    [JsonIgnore]
    public string MethodDisplay => !string.IsNullOrWhiteSpace(Method) ? Method
        : PaidAtBilling is > 0m ? $"{PaidAtBillingMethod} {PaidAtBilling:N2}".Trim() : string.Empty;

    /// <summary>Friendly row type for the grid / print.</summary>
    [JsonIgnore] public string TypeLabel => PartyStatementConstants.RowTypeLabel(Type);
}

public class PartyStatementTotals
{
    [JsonPropertyName("debit")]  public decimal Debit { get; set; }
    [JsonPropertyName("credit")] public decimal Credit { get; set; }
}

/// <summary>Whole statement payload (<c>data</c> of the statement endpoint).</summary>
public class PartyStatement
{
    [JsonPropertyName("party")] public PartyStatementParty Party { get; set; } = new();

    [JsonPropertyName("periodFrom")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime PeriodFrom { get; set; }

    [JsonPropertyName("periodTo")]
    [JsonConverter(typeof(UtcToLocalDateTimeConverter))]
    public DateTime PeriodTo { get; set; }

    [JsonPropertyName("openingBalance")] public decimal OpeningBalance { get; set; }
    [JsonPropertyName("rows")]           public List<PartyStatementRow> Rows { get; set; } = new();
    [JsonPropertyName("closingBalance")] public decimal ClosingBalance { get; set; }
    [JsonPropertyName("totals")]         public PartyStatementTotals Totals { get; set; } = new();
}

/// <summary>
/// Body of <c>POST /ledger/parties/:partyId/statement/whatsapp</c>. Unset members are
/// omitted (never JSON null) — the server's Zod validation rejects null.
/// </summary>
public class PartyStatementWhatsAppRequest
{
    [JsonPropertyName("from")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? From { get; set; }

    [JsonPropertyName("to")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? To { get; set; }
}

/// <summary>Result of the WhatsApp statement send.</summary>
public class PartyStatementWhatsAppResult
{
    [JsonPropertyName("sent")] public bool Sent { get; set; }

    /// <summary>Skip reason (e.g. "no-mobile"); the server may also send a boolean.</summary>
    [JsonPropertyName("skipped")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Skipped { get; set; }

    [JsonPropertyName("dryRun")]    public bool? DryRun { get; set; }
    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("status")]    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("error")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Error { get; set; }
}

/// <summary>One selectable party in the statement picker (supplier or customer).</summary>
public sealed class StatementPartyOption
{
    public string PartyId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Mobile { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;

    public string Display => string.IsNullOrWhiteSpace(Mobile) ? Name : $"{Name}  ({Mobile})";
    public override string ToString() => Display;
}
