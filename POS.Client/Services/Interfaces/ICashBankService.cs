using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface ICashBankService
{
    /// <summary>
    /// List active Cash &amp; Bank accounts. When <paramref name="storeId"/> is
    /// provided, returns that store's cash drawer plus business-level accounts.
    /// </summary>
    Task<List<Account>> GetAccountsAsync(string? storeId = null);

    Task<CashBankSummary> GetSummaryAsync(string? storeId = null);
    Task<Account?> CreateAccountAsync(CreateAccountRequest request);
    Task<Account?> UpdateAccountAsync(string id, UpdateAccountRequest request);
    Task DeleteAccountAsync(string id);
    Task AdjustAsync(string id, AdjustMoneyRequest request);
    Task TransferAsync(TransferRequest request);
    Task<AccountStatementResponse?> GetStatementAsync(
        string id, string? startDate = null, string? endDate = null, int page = 1, int limit = 50);
}
