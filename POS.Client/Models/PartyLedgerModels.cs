using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>Response of <c>GET /ledger/parties/:partyId/ledger</c>. "Positive" always means money is owed.</summary>
public class PartyLedger : DetailedLedger
{
    [JsonPropertyName("party")]       public PartyLedgerParty Party { get; set; } = new();
    [JsonPropertyName("balanceSide")] public string? BalanceSide { get; set; }

    /// <summary>True when an older server answered with the plain statement (no items, no bill links).</summary>
    [JsonIgnore] public bool IsFromStatement { get; set; }

    [JsonIgnore]
    public bool IsSupplier => string.Equals(Party.Type, PartyStatementConstants.KindSupplier, StringComparison.OrdinalIgnoreCase);
}

public class PartyLedgerParty
{
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("type")]    public string Type { get; set; } = string.Empty;
    [JsonPropertyName("name")]    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("group")]   public string Group { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]  public string? Mobile { get; set; }
    [JsonPropertyName("gstin")]   public string? Gstin { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
}

/// <summary>One account of the list (<c>GET /ledger/accounts</c>).</summary>
public class PartyAccountRow
{
    [JsonPropertyName("partyId")]     public string PartyId { get; set; } = string.Empty;
    [JsonPropertyName("name")]        public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")]        public string Type { get; set; } = string.Empty;
    [JsonPropertyName("mobile")]      public string? Mobile { get; set; }
    [JsonPropertyName("balance")]     public decimal Balance { get; set; }
    [JsonPropertyName("billCount")]   public int BillCount { get; set; }
    [JsonPropertyName("totalBilled")] public decimal TotalBilled { get; set; }
    [JsonPropertyName("lastEntryAt")] public DateTime? LastEntryAt { get; set; }

    [JsonIgnore]
    public bool IsSupplier => string.Equals(Type, PartyStatementConstants.KindSupplier, StringComparison.OrdinalIgnoreCase);

    [JsonIgnore] public PartyBalanceState State => PartyBalance.State(IsSupplier, Balance);
    [JsonIgnore] public string BalanceText => PartyBalance.Text(IsSupplier, Balance);
    [JsonIgnore] public string MobileText => string.IsNullOrWhiteSpace(Mobile) ? "No mobile number" : Mobile;
}

/// <summary>Figures of the whole kind (not of the page shown).</summary>
public class PartyAccountSummary
{
    [JsonPropertyName("count")]    public int Count { get; set; }
    [JsonPropertyName("dueCount")] public int DueCount { get; set; }
    [JsonPropertyName("due")]      public decimal Due { get; set; }
    [JsonPropertyName("advance")]  public decimal Advance { get; set; }
}

public class PartyAccountPage
{
    [JsonPropertyName("rows")]       public List<PartyAccountRow> Rows { get; set; } = new();
    [JsonPropertyName("summary")]    public PartyAccountSummary Summary { get; set; } = new();
    [JsonPropertyName("page")]       public int Page { get; set; }
    [JsonPropertyName("limit")]      public int Limit { get; set; }
    [JsonPropertyName("total")]      public int Total { get; set; }
    [JsonPropertyName("totalPages")] public int TotalPages { get; set; }

    /// <summary>True when the list was put together from an older server's lists.</summary>
    [JsonIgnore] public bool IsFromOlderServer { get; set; }
}

/// <summary>What the account list is asked for.</summary>
public sealed record PartyAccountQuery(string Kind, string Search, string Filter, string Sort, int Page, int Limit);

/// <summary>Who to write to: handed to the message window.</summary>
public sealed record PartyMessageRequest(string Name, string Mobile, decimal Due);
