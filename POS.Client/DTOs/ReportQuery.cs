namespace POS.Client.DTOs;

/// <summary>
/// Shared filter payload for the transaction report screens (Sales / Purchase /
/// Franchise Sale). One reusable shape keeps the report services and view models
/// consistent. All fields are optional except pagination — an unset filter means
/// "no constraint". <see cref="FinancialYearId"/> is sent as the
/// <c>X-Financial-Year-Id</c> request header so the server scopes the result set
/// to the chosen financial year (defaults to the active FY when null).
/// </summary>
public class ReportQuery
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    /// <summary>Free-text search — customer name (sales/franchise) or bill no (purchase).</summary>
    public string? Search { get; set; }

    /// <summary>draft | confirmed | cancelled.</summary>
    public string? Status { get; set; }

    /// <summary>invoice | estimate.</summary>
    public string? BillType { get; set; }

    /// <summary>cash | credit | upi.</summary>
    public string? PaymentMethod { get; set; }

    /// <summary>paid | partial | unpaid | pending (unpaid + partial). null = all.</summary>
    public string? PaymentStatus { get; set; }

    /// <summary>Store scope. Forced to the user's own store for store-scoped roles.</summary>
    public string? StoreId { get; set; }

    /// <summary>Report scope: warehouse | store | franchise | all_stores | company. Honoured for super admins.</summary>
    public string? Scope { get; set; }

    /// <summary>Optional product filter (analytics reports). Resolved id; null = all products.</summary>
    public string? ProductId { get; set; }

    /// <summary>Inventory report — category filter. null/empty = all categories.</summary>
    public string? CategoryId { get; set; }

    /// <summary>Inventory report — batch/purchase supplier filter.</summary>
    public string? SupplierId { get; set; }

    /// <summary>Inventory report — current-stock band: in | low | out. null = all.</summary>
    public string? StockStatus { get; set; }

    /// <summary>Inventory report — exact barcode match.</summary>
    public string? Barcode { get; set; }

    /// <summary>Selected financial year id — sent as the X-Financial-Year-Id header.</summary>
    public string? FinancialYearId { get; set; }

    /// <summary>Customer contacts — all | due | repeat | inactive.</summary>
    public string? Segment { get; set; }

    /// <summary>Customer contacts — recent | name | amount | bills.</summary>
    public string? Sort { get; set; }

    /// <summary>Product purchase report — purchase | opening | all.</summary>
    public string? Source { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>Shallow copy (all members are value types / strings) - used to freeze filters for an export.</summary>
    public ReportQuery Clone() => (ReportQuery)MemberwiseClone();
}
