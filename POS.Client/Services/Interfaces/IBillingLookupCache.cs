using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Offline / slow-internet fallback for the billing lookups used by Sale Invoice and
/// Sale Return ONLY: firm (store) list, warehouse and Payment &amp; Save deposit accounts.
/// A live fetch races <see cref="Constants.BillingCachePolicy.LiveFetchTimeout"/>; a
/// success refreshes the cache, a timeout / error falls back to a cached copy no older
/// than <see cref="Constants.BillingCachePolicy.MaxCacheAge"/>.
/// </summary>
public interface IBillingLookupCache
{
    /// <summary>Active stores. Throws when offline with no usable cache (existing error path).</summary>
    Task<LookupResult<List<Store>>> GetStoresAsync();

    /// <summary>The central warehouse (null when none). Throws when offline with no usable cache.</summary>
    Task<LookupResult<Warehouse?>> GetWarehouseAsync();

    /// <summary>Deposit accounts for a store scope (null = central). Empty list when offline with no cache.</summary>
    Task<LookupResult<List<Account>>> GetDepositAccountsAsync(string? storeId);
}
