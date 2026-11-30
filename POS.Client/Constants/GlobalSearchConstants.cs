namespace POS.Client.Constants;

/// <summary>Kind of record a global-search hit points at (drives icon, section and navigation).</summary>
public enum GlobalSearchKind
{
    Product,
    Customer,
    Sale,
    Purchase,
}

/// <summary>
/// Constants for the header quick-search box (server <c>GET /search</c>). The navigation
/// keys are the existing <see cref="Services.Interfaces.INavigationService"/> screen keys.
/// </summary>
public static class GlobalSearchConstants
{
    // ── Request ─────────────────────────────────────────────────
    public const string Endpoint = "search";
    public const string QueryParam = "q";
    public const string LimitParam = "limit";

    /// <summary>Max hits requested per section.</summary>
    public const int LimitPerSection = 6;

    // ── Behaviour ───────────────────────────────────────────────
    public const int DebounceMs = 250;
    public const int MinQueryLength = 2;

    // ── Display ─────────────────────────────────────────────────
    public const string Placeholder = "Search products, customers, bills…";
    public const string SearchingText = "Searching…";
    public const string NoMatchesText = "No matches";
    public const string DateDisplayFormat = "dd-MMM-yyyy";
    public const string SubtitleSeparator = "  •  ";

    public const string ProductsSection = "Products";
    public const string CustomersSection = "Customers";
    public const string SalesSection = "Sales";
    public const string PurchasesSection = "Purchases";

    public const string ProductIcon = "📦";
    public const string CustomerIcon = "👤";
    public const string SaleIcon = "🧾";
    public const string PurchaseIcon = "📥";

    // ── Navigation targets (existing screen keys) ───────────────
    public const string ProductsScreen = "ItemList";
    public const string CustomerScreen = "PartyStatement";
    public const string SalesScreen = "SalesReport";
    public const string PurchasesScreen = "PurchaseReport";
}
