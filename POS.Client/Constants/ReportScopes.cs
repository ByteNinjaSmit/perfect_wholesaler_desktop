namespace POS.Client.Constants;

/// <summary>
/// Report scope values understood by the server (<c>report-scope.util.ts</c>) and the
/// labels the desktop scope picker shows for them. <see cref="Franchise"/> is kept for
/// server compatibility only: the UI never offers it and <see cref="Normalize"/> maps it
/// to <see cref="AllStores"/>.
/// </summary>
public static class ReportScopes
{
    public const string Company = "company";
    public const string Warehouse = "warehouse";
    public const string AllStores = "all_stores";
    public const string Store = "store";
    public const string Franchise = "franchise";

    public const string CompanyLabel = "Entire Company";
    public const string WarehouseLabel = "Warehouse";
    public const string AllStoresLabel = "All Stores";
    public const string IndividualStoreLabel = "Individual Store";
    public const string StoresHeaderLabel = "— Stores —";

    /// <summary>Maps a raw scope value to one the picker offers: franchise → all stores, empty → company.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Company;
        var v = value.Trim().ToLowerInvariant();
        return v == Franchise ? AllStores : v;
    }
}
