namespace POS.Client.Constants;

/// <summary>
/// Offline / slow-internet policy for the billing lookups (firm list, warehouse,
/// Payment &amp; Save accounts). A live fetch gets <see cref="LiveFetchTimeout"/>; past
/// that (or on error) a cached copy no older than <see cref="MaxCacheAge"/> is used.
/// </summary>
public static class BillingCachePolicy
{
    public static readonly TimeSpan LiveFetchTimeout = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan MaxCacheAge      = TimeSpan.FromDays(30);

    public const string StoresEntry          = "stores";
    public const string WarehouseEntry       = "warehouse";
    public const string AccountsEntryPrefix  = "accounts:";
    public const string CentralAccountsScope = "central";

    /// <summary>Status line shown when the firm list came from the cache.</summary>
    public static string OfflineFirmListStatus(DateTime? cachedAtUtc) =>
        $"Offline: firm list from cache ({cachedAtUtc?.ToLocalTime():dd-MM hh:mm tt})";

    public const string OfflineAccountsHint = "Accounts from offline cache";
}
