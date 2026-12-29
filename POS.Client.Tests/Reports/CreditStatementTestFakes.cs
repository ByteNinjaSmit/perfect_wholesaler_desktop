using System.Reflection;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

/// <summary>A user with chosen "module:action" rights; central unless a store user.</summary>
internal sealed class CreditPermissions : IPermissionService
{
    private readonly HashSet<string>? _rights;

    /// <param name="rights">"sales", "sales:update"…; a bare module grants read only. Null = everything.</param>
    public CreditPermissions(bool central = true, bool superAdmin = false, IEnumerable<string>? rights = null)
    {
        IsSuperAdmin = superAdmin;
        IsCentralUser = superAdmin || central;
        _rights = rights?.ToHashSet();
    }

    public bool IsSuperAdmin { get; }
    public bool IsCentralUser { get; }
    public bool CanUseWarehouseModule(string module, PermissionAction action) => IsCentralUser && Can(module, action);
    public bool Can(string module, PermissionAction action) =>
        IsSuperAdmin || _rights == null
        || _rights.Contains($"{module}:{action.ToString().ToLowerInvariant()}")
        || (action == PermissionAction.Read && _rights.Contains(module));
    public bool CanCreate(string module) => Can(module, PermissionAction.Create);
    public bool CanRead(string module) => Can(module, PermissionAction.Read);
    public bool CanUpdate(string module) => Can(module, PermissionAction.Update);
    public bool CanDelete(string module) => Can(module, PermissionAction.Delete);
    public bool CanExport(string module) => Can(module, PermissionAction.Export);
    public bool HasModule(string module) => CanRead(module);
}

/// <summary>An interface stand-in: only the methods a test scripts do anything.</summary>
public class CreditStub : DispatchProxy
{
    private Func<string, object?[], object?> _handler = (_, _) => null;

    public static T Of<T>(Func<string, object?[], object?>? handler = null) where T : class
    {
        var proxy = Create<T, CreditStub>();
        if (handler != null) ((CreditStub)(object)proxy)._handler = handler;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => _handler(method!.Name, args ?? Array.Empty<object?>());
}

internal sealed class FakeCreditStatement : ICreditStatementService
{
    public List<CreditStatementQuery> Queries { get; } = new();
    public List<CreditHistoryQuery> HistoryQueries { get; } = new();
    public List<CreditAccountQuery> AccountQueries { get; } = new();
    public List<(string Key, SettleSaleRequest Request)> Receipts { get; } = new();

    public Func<CreditStatementQuery, Task<CreditStatementResult>> OnGet { get; set; } =
        _ => Task.FromResult(new CreditStatementResult());
    public Func<CreditAccountQuery, Task<CreditAccountDetail>> OnAccount { get; set; } =
        _ => Task.FromResult(new CreditAccountDetail());
    public Func<CreditHistoryQuery, Task<CreditHistoryResult>> OnHistory { get; set; } =
        _ => Task.FromResult(new CreditHistoryResult());

    public List<CreditStatsQuery> StatsQueries { get; } = new();
    public Func<CreditStatsQuery, Task<CreditStats>> OnStats { get; set; } = _ => Task.FromResult(new CreditStats());
    public Task<CreditStats> GetStatsAsync(CreditStatsQuery query) { StatsQueries.Add(query); return OnStats(query); }

    public Task<CreditStatementResult> GetAsync(CreditStatementQuery query) { Queries.Add(query); return OnGet(query); }
    public Task<CreditAccountDetail> GetAccountAsync(CreditAccountQuery query) { AccountQueries.Add(query); return OnAccount(query); }
    public Task<CreditHistoryResult> GetHistoryAsync(CreditHistoryQuery query) { HistoryQueries.Add(query); return OnHistory(query); }

    public Task<ApiResponse<CreditReceiveResult>> ReceiveFromCustomerAsync(string key, SettleSaleRequest request)
    {
        Receipts.Add((key, request));
        return Task.FromResult(new ApiResponse<CreditReceiveResult> { Success = true });
    }
}

internal static class CreditData
{
    public static CreditStatementRow Row(
        string kind, string direction = CreditStatementConstants.Receivable, string? key = null, decimal outstanding = 100m) => new()
    {
        Key = key ?? $"{kind}~{direction}",
        Kind = kind,
        Direction = direction,
        AccountId = key ?? kind + "-id",
        PartyId = "party-" + kind,
        Name = "Name " + kind,
        Outstanding = outstanding,
        CanSettle = true,
    };

    public static CreditStatementResult Result(params CreditStatementRow[] rows) => new()
    {
        Rows = rows.ToList(),
        Kinds = CreditStatementConstants.AccountKinds.ToList(),
        Total = rows.Length,
        Summary = new CreditStatementSummary
        {
            ToReceive = 300m,
            ToPay = 50m,
            Net = 250m,
            ByKind = new()
            {
                new CreditKindTotal { Kind = "customer", Receivable = 300m },
                new CreditKindTotal { Kind = "supplier", Payable = 50m },
            },
        },
    };

    public static CreditStatementActions Actions(
        ICreditStatementService statement, IPermissionService permissions,
        IFranchiseSalesService? franchise = null, IFinancialYearService? years = null) => new(
        statement,
        franchise ?? CreditStub.Of<IFranchiseSalesService>(),
        CreditStub.Of<ICashBankService>(),
        CreditStub.Of<IPartyStatementService>(),
        CreditStub.Of<IStaffSettlementService>(),
        CreditStub.Of<IExpenseService>(),
        years ?? new FakeFinancialYears(),
        new FakeAuth(new UserInfo()),
        permissions,
        null!);

    public static CreditStatementViewModel ViewModel(FakeCreditStatement service, IPermissionService permissions, UserInfo? user = null) =>
        new(service, Actions(service, permissions), new FakeFinancialYears(), new FakeStoreService(),
            new FakeAuth(user ?? new UserInfo()), permissions, null!);
}
