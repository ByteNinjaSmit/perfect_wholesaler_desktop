using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IFranchiseSalesService
{
    Task<Warehouse?> GetWarehouseAsync();
    Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request);
    Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request);
    Task<SaleDetail?> GetDetailAsync(string id);
    Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id);
    /// <summary>Receive a payment (one or more Cash &amp; Bank legs) against a credit franchise sale.</summary>
    Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request);
    Task<string> GetNextBillNoAsync();
    Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null);

    /// <summary>Franchise Sale List report — filtered/paged list scoped to the chosen financial year.</summary>
    Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query);

    /// <summary>Header stats for the Franchise Sale List — aggregated over the same filter set.</summary>
    Task<SalesReportSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>Per-branch accounts (sales / received / outstanding + which account received how much), same filters as the list.</summary>
    Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query);

    /// <summary>One branch's totals, outstanding bills (oldest first) and payment history, within the chosen financial year.</summary>
    Task<FranchiseBranchAccountDetail> GetBranchAccountAsync(string storeId, string? financialYearId);

    /// <summary>One branch's receivable statement (opening, bills/payments with running balance, closing) for a date range (null = the financial year to today).</summary>
    Task<FranchiseBranchStatement> GetBranchStatementAsync(string storeId, DateTime? from, DateTime? to, string? financialYearId);

    /// <summary>The branch's detailed ledger (every voucher with bill breakup and items) over all financial years.</summary>
    Task<FranchiseLedger> GetLedgerAsync(string storeId, DateTime from, DateTime to);

    /// <summary>The server-built ledger PDF: the one layout used for Save PDF, Print and WhatsApp.</summary>
    Task<byte[]> DownloadLedgerPdfAsync(string storeId, DateTime from, DateTime to);

    /// <summary>Send the ledger PDF to the branch on WhatsApp (head office only).</summary>
    Task<PartyStatementWhatsAppResult> SendLedgerWhatsAppAsync(string storeId, DateTime from, DateTime to);

    /// <summary>The branch's entered old balance (positive = the branch owes head office).</summary>
    Task<FranchiseOpeningBalance> GetOpeningBalanceAsync(string storeId);

    /// <summary>Save the branch's old balance (head office only).</summary>
    Task SaveOpeningBalanceAsync(string storeId, FranchiseOpeningBalance balance);

    /// <summary>
    /// Receive ONE payment from a branch; the server applies it to the branch's oldest due bills first (FIFO) in a
    /// single transaction and posts it to the chosen head-office Cash &amp; Bank accounts.
    /// </summary>
    Task<ApiResponse<FranchiseSaleCreateResult>> SettleBranchAsync(string storeId, SettleSaleRequest request, string? financialYearId);
}
