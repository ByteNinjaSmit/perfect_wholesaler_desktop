using System.IO;
using System.Net.Http;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.LocalStore;
using Xunit;

namespace POS.Client.Tests.Billing;

public class BillingLookupCacheTests : IDisposable
{
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(150);

    private readonly TempFolder _dir = new();
    private readonly FakeStoreService _stores = new();
    private readonly FakeWarehouseService _warehouse = new();
    private readonly FakeCashBankService _cashBank = new();
    private readonly FakeScopeKey _scope = new();
    private DateTime _now = new(2026, 12, 3, 6, 0, 0, DateTimeKind.Utc);

    public void Dispose() => _dir.Dispose();

    private BillingLookupCache Cache(TimeSpan? timeout = null) => new(
        _stores, _warehouse, _cashBank, _scope,
        new LocalJsonFileStore("billing-lookup-cache.json", _dir.Path),
        timeout ?? ShortTimeout, BillingCachePolicy.MaxCacheAge, () => _now);

    private static List<Store> TwoStores() => new() { new() { Id = "a", Name = "Store A" }, new() { Id = "b", Name = "Store B" } };

    [Fact]
    public async Task Online_ReturnsLive_AndWritesCache()
    {
        _stores.OnGetAll = _ => Task.FromResult(TwoStores());
        var r = await Cache().GetStoresAsync();

        Assert.False(r.FromCache);
        Assert.Equal(2, r.Value.Count);
        Assert.True(File.Exists(Path.Combine(_dir.Path, "billing-lookup-cache.json")));
    }

    [Fact]
    public async Task Offline_FallsBackToCache_WithSavedTime()
    {
        var cache = Cache();
        _stores.OnGetAll = _ => Task.FromResult(TwoStores());
        await cache.GetStoresAsync();
        var savedAt = _now;

        _now = _now.AddHours(5);
        _stores.OnGetAll = _ => Task.FromException<List<Store>>(new HttpRequestException("offline"));
        var r = await cache.GetStoresAsync();

        Assert.True(r.FromCache);
        Assert.Equal(savedAt, r.CachedAtUtc);
        Assert.Equal(new[] { "a", "b" }, r.Value.Select(s => s.Id));
    }

    [Fact]
    public async Task SlowLink_TimesOutToCache_AndLateResultRefreshesCache()
    {
        var cache = Cache();
        _stores.OnGetAll = _ => Task.FromResult(TwoStores());
        await cache.GetStoresAsync();

        var gate = new TaskCompletionSource<List<Store>>();
        _stores.OnGetAll = _ => gate.Task;
        var r = await cache.GetStoresAsync();
        Assert.True(r.FromCache);
        Assert.Equal(2, r.Value.Count);

        // The live call lands later: it still refreshes the cache in the background.
        _now = _now.AddMinutes(1);
        gate.SetResult(new List<Store> { new() { Id = "c", Name = "Store C" } });
        await Task.Delay(100);

        _stores.OnGetAll = _ => Task.FromException<List<Store>>(new HttpRequestException("offline"));
        var after = await cache.GetStoresAsync();
        Assert.Equal("c", Assert.Single(after.Value).Id);
    }

    [Fact]
    public async Task CacheOlderThanMaxAge_IsIgnored_StoresRethrow()
    {
        var cache = Cache();
        _stores.OnGetAll = _ => Task.FromResult(TwoStores());
        await cache.GetStoresAsync();

        _now = _now + BillingCachePolicy.MaxCacheAge + TimeSpan.FromMinutes(1);
        _stores.OnGetAll = _ => Task.FromException<List<Store>>(new HttpRequestException("offline"));
        await Assert.ThrowsAsync<HttpRequestException>(() => cache.GetStoresAsync());
    }

    [Fact]
    public async Task FirstRunOffline_NoCache_StoresRethrowLiveError()
    {
        _stores.OnGetAll = _ => Task.FromException<List<Store>>(new HttpRequestException("offline"));
        await Assert.ThrowsAsync<HttpRequestException>(() => Cache().GetStoresAsync());
    }

    [Fact]
    public async Task Accounts_NoCache_Offline_ReturnsEmpty()
    {
        _cashBank.OnGetAccounts = (_, _) => Task.FromException<List<Account>>(new HttpRequestException("offline"));
        var r = await Cache().GetDepositAccountsAsync("s1");
        Assert.Empty(r.Value);
        Assert.False(r.FromCache);
    }

    [Fact]
    public async Task Accounts_CachedPerStore_KeepStoreScope()
    {
        var cache = Cache();
        _cashBank.OnGetAccounts = (storeId, _) => Task.FromResult(new List<Account>
        {
            new() { Id = "drawer-" + storeId, Type = "cash", Name = "Cash in Hand", Store = new PopulatedRef { Id = storeId!, Name = "Store " + storeId } },
            new() { Id = "upi", Type = "upi", Name = "UPI" },
        });
        await cache.GetDepositAccountsAsync("s1");
        await cache.GetDepositAccountsAsync("s2");

        _cashBank.OnGetAccounts = (_, _) => Task.FromException<List<Account>>(new HttpRequestException("offline"));
        var r1 = await cache.GetDepositAccountsAsync("s1");
        var r2 = await cache.GetDepositAccountsAsync("s2");

        Assert.True(r1.FromCache);
        var drawer = r1.Value.Single(a => a.IsCash);
        Assert.Equal("drawer-s1", drawer.Id);
        Assert.Equal("s1", drawer.ScopeStoreId);
        Assert.Equal("Store s1", drawer.StoreName);
        Assert.Equal(string.Empty, r1.Value.Single(a => !a.IsCash).ScopeStoreId);   // head office stays unscoped
        Assert.Equal("drawer-s2", r2.Value.Single(a => a.IsCash).Id);
    }

    [Fact]
    public async Task DifferentUser_DoesNotSeeOtherUsersCache()
    {
        var cache = Cache();
        _stores.OnGetAll = _ => Task.FromResult(TwoStores());
        await cache.GetStoresAsync();

        _scope.Current = "api.test|cashier|manager|s1";
        _stores.OnGetAll = _ => Task.FromException<List<Store>>(new HttpRequestException("offline"));
        await Assert.ThrowsAsync<HttpRequestException>(() => cache.GetStoresAsync());
    }

    [Fact]
    public async Task Warehouse_RoundTripsThroughCache()
    {
        var cache = Cache();
        _warehouse.OnGet = _ => Task.FromResult<Warehouse?>(new Warehouse { Id = "w1", Name = "Central" });
        await cache.GetWarehouseAsync();

        _warehouse.OnGet = _ => Task.FromException<Warehouse?>(new HttpRequestException("offline"));
        var r = await cache.GetWarehouseAsync();
        Assert.True(r.FromCache);
        Assert.Equal("w1", r.Value!.Id);
    }

    [Fact]
    public void OfflineStatusLine_MentionsCache()
        => Assert.StartsWith("Offline: firm list from cache (", BillingCachePolicy.OfflineFirmListStatus(DateTime.UtcNow));
}
