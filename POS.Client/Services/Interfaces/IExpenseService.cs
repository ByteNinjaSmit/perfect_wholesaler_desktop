using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Client for the Expense payable-account API (accounts / entries / settlements).
/// All calls are store-scope aware on the server; the desktop passes an optional
/// storeId only for the super-admin store filter.
/// </summary>
public interface IExpenseService
{
    Task<ExpenseSummary> GetSummaryAsync(string? storeId = null);

    Task<PaginatedApiResponse<ExpenseAccount>> GetAccountsAsync(
        string? storeId = null, string? status = null, string? search = null,
        bool activeOnly = true, int page = 1, int limit = 100);

    Task<ExpenseAccount?> GetAccountAsync(string id);
    Task<ExpenseAccount?> CreateAccountAsync(CreateExpenseAccountRequest request);
    Task<ExpenseAccount?> UpdateAccountAsync(string id, UpdateExpenseAccountRequest request);
    Task DeleteAccountAsync(string id);

    Task<PaginatedApiResponse<ExpenseEntry>> GetEntriesAsync(string accountId, int page = 1, int limit = 100);
    Task<ExpenseEntry?> CreateEntryAsync(string accountId, CreateExpenseEntryRequest request);
    Task DeleteEntryAsync(string entryId);

    Task<PaginatedApiResponse<ExpenseSettlement>> GetSettlementsAsync(string accountId, int page = 1, int limit = 100);
    Task<ExpenseSettlement?> CreateSettlementAsync(string accountId, CreateSettlementRequest request);
}
