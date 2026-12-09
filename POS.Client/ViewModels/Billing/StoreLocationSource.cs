using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Billing;

/// <summary>
/// Retail billing location: the signed-in user's store (store user, locked) or the live firm list
/// (super admin, with the per-device remembered / first-billable default). The logic moved verbatim
/// out of SalesViewModel so the retail Sale Invoice behaves exactly as before.
/// </summary>
public sealed class StoreLocationSource : IBillingLocationSource
{
    private readonly IAuthService _auth;
    private readonly IProductService _products;
    private readonly ICashSessionService _cashSessions;
    private readonly IFirmSelectionStore _firmSelection;
    private readonly IBillingLookupCache _lookupCache;

    public StoreLocationSource(
        IAuthService auth,
        IProductService products,
        ICashSessionService cashSessions,
        IFirmSelectionStore firmSelection,
        IBillingLookupCache lookupCache)
    {
        _auth = auth;
        _products = products;
        _cashSessions = cashSessions;
        _firmSelection = firmSelection;
        _lookupCache = lookupCache;
    }

    public async Task<BillingLocations> LoadAsync()
    {
        var user = _auth.CurrentUser;
        if (user == null) return new BillingLocations(Array.Empty<Store>(), null, false, false, null);

        bool isSuperAdmin = string.Equals(user.Role, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase);
        if (isSuperAdmin)
        {
            // Live firm list with a 4 s budget; slow / offline falls back to the cache.
            var lookup = await _lookupCache.GetStoresAsync();
            var stores = lookup.Value;
            var selected = await PickRememberedAsync(stores)
                           ?? await PickDefaultAsync(stores)
                           ?? stores.FirstOrDefault();
            string? offline = lookup.FromCache ? BillingCachePolicy.OfflineFirmListStatus(lookup.CachedAtUtc) : null;
            return new BillingLocations(stores, selected, Editable: true, FirmMemoryEnabled: true, offline);
        }

        var store = new Store
        {
            Id       = user.StoreId ?? string.Empty,
            Name     = user.StoreName ?? user.FirmName,
            IsActive = true,
        };
        return new BillingLocations(new[] { store }, store, Editable: false, FirmMemoryEnabled: false, null);
    }

    public Task<StoreProductLookup?> FindByBarcodeAsync(string locationId, string code, CancellationToken ct = default)
        => _products.GetFromStoreByBarcodeAsync(locationId, code);

    public Task<List<StoreProductLookup>> SearchAsync(string locationId, string query, int limit, CancellationToken ct = default)
        => _products.SearchInStoreAsync(locationId, query, limit, ct);

    public string? ScopeStoreId(string? locationId) => locationId;

    /// <summary>
    /// The firm this super admin last billed from on this device — only while it is still
    /// in the list and its cash session allows billing (same check as the default pick).
    /// A gate transport error (offline) keeps the remembered firm; a block falls through
    /// to <see cref="PickDefaultAsync"/>, so the invoice never opens blocked.
    /// </summary>
    private async Task<Store?> PickRememberedAsync(IReadOnlyList<Store> stores)
    {
        var remembered = FirmSelectionResolver.Resolve<Store>(
            stores, s => FirmOptionKeys.Store(s.Id), _firmSelection.GetLast(FirmSelectionScreens.SaleInvoice), null);
        if (remembered == null || string.IsNullOrEmpty(remembered.Id)) return null;
        try
        {
            var active = await _cashSessions.GetActiveAsync(remembered.Id);
            return CashSessionGate.Evaluate(active, remembered.Name).Allowed ? remembered : null;
        }
        catch
        {
            return remembered;
        }
    }

    /// <summary>
    /// Super admin has no home store, so the first store in the list used to be selected
    /// even when it had no cash session today — the invoice then opened blocked with no
    /// way to reach the Firm combo. Prefer the first store that is allowed to bill right
    /// now; fall back to null (caller keeps the first store) when none is, or on any error.
    /// </summary>
    private async Task<Store?> PickDefaultAsync(IReadOnlyList<Store> stores)
    {
        foreach (var store in stores)
        {
            if (string.IsNullOrEmpty(store.Id)) continue;
            try
            {
                var active = await _cashSessions.GetActiveAsync(store.Id);
                if (CashSessionGate.Evaluate(active, store.Name).Allowed) return store;
            }
            catch
            {
                return null; // API unreachable — do not guess; keep the default selection.
            }
        }
        return null;
    }
}
