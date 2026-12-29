using POS.Client.Constants;

namespace POS.Client.DTOs;

/// <summary>Filters of GET /reports/credit-statement. Outstanding is all-time, so there is no date or FY.</summary>
public sealed record CreditStatementQuery
{
    public string? Scope { get; init; }
    public string? StoreId { get; init; }
    public string Kind { get; init; } = CreditStatementConstants.KindAll;
    public string Direction { get; init; } = CreditStatementConstants.DirectionAll;
    public string Status { get; init; } = CreditStatementConstants.StatusOpen;
    public string? Search { get; init; }
    public string Sort { get; init; } = CreditStatementConstants.SortOutstanding;
    public string Age { get; init; } = CreditStatementFilters.AgeAll;
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }
    public int? IdleDays { get; init; }
    public int Page { get; init; } = 1;
    public int Limit { get; init; } = 50;
}

/// <summary>Filters of GET /reports/credit-statement/history.</summary>
public sealed record CreditHistoryQuery
{
    public string? Scope { get; init; }
    public string? StoreId { get; init; }
    public string? Kind { get; init; }
    public string Flow { get; init; } = CreditStatementConstants.FlowAll;
    public string? AccountId { get; init; }
    public string Method { get; init; } = CreditStatementFilters.MethodAll;
    public DateTime DateFrom { get; init; }
    public DateTime DateTo { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int Limit { get; init; } = 50;
}

/// <summary>GET /reports/credit-statement/stats: follows the scope picker only.</summary>
public sealed record CreditStatsQuery(string? Scope = null, string? StoreId = null);

/// <summary>One account in one direction: GET /reports/credit-statement/accounts/:kind/:id.</summary>
public sealed record CreditAccountQuery(string Kind, string Id, string Direction, string? Scope = null, string? StoreId = null);
