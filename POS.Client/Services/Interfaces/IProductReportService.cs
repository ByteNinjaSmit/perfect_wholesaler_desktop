using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// What the product-wise reports need beyond their lists. Failures throw; an older server is told apart by its
/// "not found".
/// </summary>
public interface IProductReportService
{
    Task<ProductDetail> GetSalesDetailAsync(string productId, ReportQuery query);

    /// <summary><see cref="ReportQuery.Source"/> picks bills, opening stock or both, as in the list.</summary>
    Task<ProductDetail> GetPurchaseDetailAsync(string productId, ReportQuery query);

    /// <summary>Null when the server is too old to know about opening stock here.</summary>
    Task<ProductPurchaseSummary?> GetPurchaseSummaryAsync(ReportQuery query);
}
