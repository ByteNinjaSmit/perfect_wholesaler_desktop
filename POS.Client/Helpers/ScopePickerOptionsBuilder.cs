using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Helpers;

/// <summary>
/// Builds the option list of the single scope picker (pure, unit-tested).
///   • scope-aware reports: Entire Company, Warehouse, All Stores, "— Stores —", each store.
///   • plain list reports:  All Stores, each store (the legacy store combo's choices).
/// The "All Stores" placeholder (empty id) in the incoming list is skipped.
/// </summary>
public static class ScopePickerOptionsBuilder
{
    public static IReadOnlyList<ScopePickerOption> Build(IEnumerable<StoreOption>? stores, bool includeAggregateScopes)
    {
        var storeOptions = (stores ?? Enumerable.Empty<StoreOption>())
            .Where(s => !string.IsNullOrWhiteSpace(s.Id))
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .Select(s => new ScopePickerOption
            {
                Kind = ScopePickerKind.Store,
                Label = s.Name,
                ScopeValue = ReportScopes.Store,
                StoreId = s.Id,
            })
            .ToList();

        var options = new List<ScopePickerOption>();
        if (includeAggregateScopes)
        {
            options.Add(new ScopePickerOption { Kind = ScopePickerKind.Company, Label = ReportScopes.CompanyLabel, ScopeValue = ReportScopes.Company });
            options.Add(new ScopePickerOption { Kind = ScopePickerKind.Warehouse, Label = ReportScopes.WarehouseLabel, ScopeValue = ReportScopes.Warehouse });
        }
        options.Add(new ScopePickerOption { Kind = ScopePickerKind.AllStores, Label = ReportScopes.AllStoresLabel, ScopeValue = ReportScopes.AllStores });

        if (includeAggregateScopes && storeOptions.Count > 0)
            options.Add(new ScopePickerOption { Kind = ScopePickerKind.Header, Label = ReportScopes.StoresHeaderLabel });

        options.AddRange(storeOptions);
        return options;
    }
}
