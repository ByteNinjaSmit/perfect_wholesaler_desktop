using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Warehouse Selling API (<c>/warehouse-sales</c>): the billing calls (via <see cref="ISaleBillingApi"/>)
/// plus the context, settlement and Warehouse Sale List report calls (list, summary, customer accounts).
/// </summary>
public interface IWarehouseSalesService : ISaleBillingApi
{
    /// <summary>The business warehouse (id + name) and the next bill number; null when the call fails.</summary>
    Task<WarehouseSaleContext?> GetContextAsync();

    /// <summary>Receive a payment (one or more company-account legs) against an unpaid warehouse bill.</summary>
    Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request);

    /// <summary>Send the bill's receipt (PDF) to the customer on WhatsApp again; <c>Sent</c> is false with a message when it could not go out.</summary>
    Task<WhatsAppResendResult> ResendWhatsAppReceiptAsync(string id);

    /// <summary>Warehouse Sale List — filtered, paged list scoped to the chosen financial year (never store-scoped).</summary>
    Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query);

    /// <summary>Header stats (bills / revenue / paid / unpaid) over the same filter set as the list.</summary>
    Task<SalesReportSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>Customer accounts: confirmed invoices grouped by customer with the cash / bank / UPI received split.</summary>
    Task<WarehouseAccountsReport> GetAccountsAsync(ReportQuery query);
}
