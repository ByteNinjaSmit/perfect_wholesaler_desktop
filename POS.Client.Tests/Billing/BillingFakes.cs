using System.IO;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Tests.Billing;

/// <summary>Test doubles for the billing lookup cache: each live call is scripted per test.</summary>
internal sealed class FakeScopeKey : IUserScopeKeyProvider
{
    public string Current { get; set; } = "api.test|admin|super_admin|-";
}

internal sealed class FakeStoreService : IStoreService
{
    public Func<CancellationToken, Task<List<Store>>> OnGetAll { get; set; } = _ => Task.FromResult(new List<Store>());
    public int Calls { get; private set; }

    public Task<List<Store>> GetAllAsync() => GetAllAsync(CancellationToken.None);
    public Task<List<Store>> GetAllAsync(CancellationToken ct) { Calls++; return OnGetAll(ct); }
    public Task<PagedResponse<Store>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null) => throw new NotSupportedException();
    public Task<ApiResponse<Store>> CreateAsync(StoreRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Store>> UpdateAsync(string id, StoreRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Store>> SetActiveAsync(string id, bool isActive) => throw new NotSupportedException();
}

internal sealed class FakeWarehouseService : IWarehouseService
{
    public Func<CancellationToken, Task<Warehouse?>> OnGet { get; set; } = _ => Task.FromResult<Warehouse?>(null);

    public Task<Warehouse?> GetAsync() => GetAsync(CancellationToken.None);
    public Task<Warehouse?> GetAsync(CancellationToken ct) => OnGet(ct);
    public Task<ApiResponse<Warehouse>> CreateAsync(WarehouseRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Warehouse>> UpdateAsync(WarehouseRequest request) => throw new NotSupportedException();
}

internal sealed class FakeCashBankService : ICashBankService
{
    public Func<string?, CancellationToken, Task<List<Account>>> OnGetAccounts { get; set; } =
        (_, _) => Task.FromResult(new List<Account>());

    public async Task<List<Account>> GetAccountsAsync(string? storeId = null)
    {
        try { return await OnGetAccounts(storeId, CancellationToken.None); }
        catch { return new List<Account>(); }
    }

    public Task<List<Account>> GetAccountsOrThrowAsync(string? storeId, CancellationToken ct) => OnGetAccounts(storeId, ct);
    /// <summary>Every filter the account screen asked the list and the totals for.</summary>
    public List<AccountListFilter> ListFilters { get; } = new();
    public List<AccountListFilter> SummaryFilters { get; } = new();

    public Task<List<Account>> ListAccountsAsync(AccountListFilter filter)
    {
        ListFilters.Add(filter);
        return GetAccountsAsync(filter.StoreId);
    }

    public Task<CashBankSummary> GetSummaryAsync(AccountListFilter filter)
    {
        SummaryFilters.Add(filter);
        return Task.FromResult(new CashBankSummary());
    }
    public Task<Account?> CreateAccountAsync(CreateAccountRequest request) => throw new NotSupportedException();
    public Task<Account?> UpdateAccountAsync(string id, UpdateAccountRequest request) => throw new NotSupportedException();
    public Task DeleteAccountAsync(string id) => throw new NotSupportedException();
    public Task AdjustAsync(string id, AdjustMoneyRequest request) => throw new NotSupportedException();
    public Task TransferAsync(TransferRequest request) => throw new NotSupportedException();
    public Task<AccountStatementResponse?> GetStatementAsync(string id, string? startDate = null, string? endDate = null, int page = 1, int limit = 50)
        => throw new NotSupportedException();
}

/// <summary>Disposable temp folder for LocalJsonFileStore-backed tests.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pw-tests-" + Guid.NewGuid().ToString("N"));

    public TempFolder() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch { /* ignore */ }
    }
}
