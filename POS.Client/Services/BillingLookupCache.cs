using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Services.LocalStore;

namespace POS.Client.Services;

/// <summary>
/// <see cref="IBillingLookupCache"/> over <c>%AppData%\PerfectWholesaler\billing-lookup-cache.json</c>
/// (<c>{ "{userScopeKey}|stores": { "savedAtUtc", "payload" }, … }</c>).
/// <list type="bullet">
/// <item>Live success → cache refreshed, value returned (<c>FromCache=false</c>).</item>
/// <item>Timeout / error → cached copy if younger than the max age (<c>FromCache=true</c>).</item>
/// <item>No usable cache → stores / warehouse wait for and surface the live call (same as
///   before); accounts return an empty list (dialog keeps method-only splits).</item>
/// <item>A timed-out live call is NOT cancelled: when it lands later it still refreshes
///   the cache in the background; the UI ignores it.</item>
/// </list>
/// The file holds names and ids only — no secrets.
/// </summary>
public sealed class BillingLookupCache : IBillingLookupCache
{
    private readonly IStoreService _stores;
    private readonly IWarehouseService _warehouse;
    private readonly ICashBankService _cashBank;
    private readonly IUserScopeKeyProvider _scopeKey;
    private readonly LocalJsonFileStore _file;
    private readonly TimeSpan _liveTimeout;
    private readonly TimeSpan _maxAge;
    private readonly Func<DateTime> _utcNow;

    public BillingLookupCache(
        IStoreService stores, IWarehouseService warehouse, ICashBankService cashBank, IUserScopeKeyProvider scopeKey)
        : this(stores, warehouse, cashBank, scopeKey,
               new LocalJsonFileStore(LocalStorePaths.BillingLookupCacheFile),
               BillingCachePolicy.LiveFetchTimeout, BillingCachePolicy.MaxCacheAge, () => DateTime.UtcNow)
    {
    }

    public BillingLookupCache(
        IStoreService stores, IWarehouseService warehouse, ICashBankService cashBank, IUserScopeKeyProvider scopeKey,
        LocalJsonFileStore file, TimeSpan liveTimeout, TimeSpan maxAge, Func<DateTime> utcNow)
    {
        _stores      = stores;
        _warehouse   = warehouse;
        _cashBank    = cashBank;
        _scopeKey    = scopeKey;
        _file        = file;
        _liveTimeout = liveTimeout;
        _maxAge      = maxAge;
        _utcNow      = utcNow;
    }

    public Task<LookupResult<List<Store>>> GetStoresAsync() =>
        FetchAsync(BillingCachePolicy.StoresEntry, ct => _stores.GetAllAsync(ct), missingFallback: null);

    public Task<LookupResult<Warehouse?>> GetWarehouseAsync() =>
        FetchAsync(BillingCachePolicy.WarehouseEntry, ct => _warehouse.GetAsync(ct), missingFallback: null);

    public async Task<LookupResult<List<Account>>> GetDepositAccountsAsync(string? storeId)
    {
        var scope = string.IsNullOrWhiteSpace(storeId) ? BillingCachePolicy.CentralAccountsScope : storeId.Trim();
        var result = await FetchAsync(
            BillingCachePolicy.AccountsEntryPrefix + scope,
            async ct => (await _cashBank.GetAccountsOrThrowAsync(storeId, ct).ConfigureAwait(false))
                .Select(CachedAccount.From).ToList(),
            missingFallback: () => new List<CachedAccount>()).ConfigureAwait(false);

        return new LookupResult<List<Account>>(
            result.Value.Select(c => c.ToAccount()).ToList(), result.FromCache, result.CachedAtUtc);
    }

    // ── Core: live fetch racing the timeout, cache fallback ──────────────────────

    private async Task<LookupResult<T>> FetchAsync<T>(
        string entry, Func<CancellationToken, Task<T>> live, Func<T>? missingFallback)
    {
        var scope = _scopeKey.Current;
        string? key = string.IsNullOrWhiteSpace(scope) ? null : $"{scope}|{entry}";

        var liveTask = RunLiveAsync(key, live);
        // Observe a late failure so it never surfaces as an unobserved task exception.
        _ = liveTask.ContinueWith(t => _ = t.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        var first = await Task.WhenAny(liveTask, Task.Delay(_liveTimeout)).ConfigureAwait(false);
        if (first == liveTask && liveTask.Status == TaskStatus.RanToCompletion)
            return new LookupResult<T>(liveTask.Result, false, null);

        if (key != null && TryReadCache<T>(key, out var cached, out var savedAtUtc))
            return new LookupResult<T>(cached, true, savedAtUtc);

        if (missingFallback != null) return new LookupResult<T>(missingFallback(), false, null);

        // No usable cache: keep today's behaviour — wait for the live call and surface its error.
        return new LookupResult<T>(await liveTask.ConfigureAwait(false), false, null);
    }

    private async Task<T> RunLiveAsync<T>(string? key, Func<CancellationToken, Task<T>> live)
    {
        var value = await live(CancellationToken.None).ConfigureAwait(false);
        if (key != null) WriteCache(key, value);
        return value;
    }

    private void WriteCache<T>(string key, T value)
    {
        try
        {
            var entry = new CacheEntry { SavedAtUtc = _utcNow(), Payload = JsonSerializer.SerializeToElement(value) };
            _file.Update<Dictionary<string, CacheEntry>>(map => map[key] = entry);
        }
        catch { /* best-effort */ }
    }

    private bool TryReadCache<T>(string key, out T value, out DateTime? savedAtUtc)
    {
        value = default!;
        savedAtUtc = null;
        try
        {
            var map = _file.Read<Dictionary<string, CacheEntry>>();
            if (!map.TryGetValue(key, out var entry) || entry == null) return false;
            if (entry.Payload.ValueKind == JsonValueKind.Undefined) return false;

            var savedAt = DateTime.SpecifyKind(entry.SavedAtUtc, DateTimeKind.Utc);
            if (_utcNow() - savedAt > _maxAge) return false;

            value = entry.Payload.Deserialize<T>()!;
            savedAtUtc = savedAt;
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ── File shapes ──────────────────────────────────────────────────────────────

    public sealed class CacheEntry
    {
        [JsonPropertyName("savedAtUtc")] public DateTime SavedAtUtc { get; set; }
        [JsonPropertyName("payload")]    public JsonElement Payload { get; set; }
    }

    /// <summary>
    /// Flat account snapshot. <see cref="Account.Store"/> serializes as a bare id, so the
    /// store name is kept here explicitly to round-trip the scope intact.
    /// </summary>
    public sealed class CachedAccount
    {
        [JsonPropertyName("id")]            public string Id { get; set; } = string.Empty;
        [JsonPropertyName("type")]          public string Type { get; set; } = string.Empty;
        [JsonPropertyName("name")]          public string Name { get; set; } = string.Empty;
        [JsonPropertyName("accountNumber")] public string AccountNumber { get; set; } = string.Empty;
        [JsonPropertyName("upiId")]         public string UpiId { get; set; } = string.Empty;
        [JsonPropertyName("bankName")]      public string BankName { get; set; } = string.Empty;
        [JsonPropertyName("storeId")]       public string? StoreId { get; set; }
        [JsonPropertyName("storeName")]     public string? StoreName { get; set; }
        /// <summary>Null in a cache written before accounts could be shared.</summary>
        [JsonPropertyName("sharedStoreIds")] public List<string>? SharedStoreIds { get; set; }
        [JsonPropertyName("usedByHeadOffice")] public bool UsedByHeadOffice { get; set; }
        [JsonPropertyName("isSystem")]      public bool IsSystem { get; set; }
        [JsonPropertyName("isActive")]      public bool IsActive { get; set; } = true;
        // Balance at fetch time: a live fetch carries the real figure, an offline read a last-known one.
        [JsonPropertyName("currentBalance")] public decimal CurrentBalance { get; set; }

        public static CachedAccount From(Account a) => new()
        {
            Id            = a.Id,
            Type          = a.Type,
            Name          = a.Name,
            AccountNumber = a.AccountNumber,
            UpiId         = a.UpiId,
            BankName      = a.BankName,
            StoreId       = a.Store?.HasValue == true ? a.Store.Id : null,
            StoreName     = a.Store?.Name,
            SharedStoreIds = a.SharedStores.Select(s => s.Id).ToList(),
            UsedByHeadOffice = a.UsedByHeadOffice,
            IsSystem      = a.IsSystem,
            IsActive      = a.IsActive,
            CurrentBalance = a.CurrentBalance,
        };

        public Account ToAccount() => new()
        {
            Id            = Id,
            Type          = Type,
            Name          = Name,
            AccountNumber = AccountNumber,
            UpiId         = UpiId,
            BankName      = BankName,
            Store         = string.IsNullOrWhiteSpace(StoreId) ? null : new PopulatedRef { Id = StoreId, Name = StoreName ?? string.Empty },
            SharedStores  = SharedStoreIds?.Select(id => new PopulatedRef { Id = id }).ToList() ?? new(),
            UsedByHeadOffice = UsedByHeadOffice,
            IsSystem      = IsSystem,
            IsActive      = IsActive,
            CurrentBalance = CurrentBalance,
        };
    }
}
