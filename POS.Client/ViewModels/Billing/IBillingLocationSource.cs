using POS.Client.Models;

namespace POS.Client.ViewModels.Billing;

/// <summary>What the billing screen's "Firm" combo shows after a location source has loaded.</summary>
/// <param name="Items">Selectable locations (stores for retail; the single warehouse for Warehouse Selling).</param>
/// <param name="Selected">The initial selection (null when nothing is billable).</param>
/// <param name="Editable">False locks the combo (store user / warehouse).</param>
/// <param name="FirmMemoryEnabled">True when a firm change is remembered per device (super admin retail only).</param>
/// <param name="OfflineStatus">Status line when the list came from the offline cache (else null).</param>
public sealed record BillingLocations(
    IReadOnlyList<Store> Items,
    Store? Selected,
    bool Editable,
    bool FirmMemoryEnabled,
    string? OfflineStatus);

/// <summary>
/// Where a billing screen sells from: which locations it offers, how it finds stock in one,
/// and which store id scopes its batches / requests. Retail = the user's stores; Warehouse
/// Selling = the one warehouse (store id null). Sources are stateless: the selected location id
/// is passed in.
/// </summary>
public interface IBillingLocationSource
{
    Task<BillingLocations> LoadAsync();

    /// <summary>Exact-barcode lookup in the location's stock (null when unknown).</summary>
    Task<StoreProductLookup?> FindByBarcodeAsync(string locationId, string code, CancellationToken ct = default);

    /// <summary>Name / barcode search in the location's stock.</summary>
    Task<List<StoreProductLookup>> SearchAsync(string locationId, string query, int limit, CancellationToken ct = default);

    /// <summary>
    /// Store id that scopes batch lists, the saved bill and the payment accounts:
    /// the location id itself for retail, <c>null</c> for the warehouse (company level).
    /// </summary>
    string? ScopeStoreId(string? locationId);
}
