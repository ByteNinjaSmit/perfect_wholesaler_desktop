using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Cash ↔ Online exchanges (gave cash / received online, or vice versa).</summary>
public interface ICashExchangeService
{
    Task<CashExchange?> CreateAsync(CreateExchangeRequest request);
    Task<PagedResponse<CashExchange>> ListAsync(CashExchangeQuery query, int page = 1, int limit = 30);
    Task<CashExchangeSummary> GetSummaryAsync(string? storeId, string? dateFrom, string? dateTo);
    Task<CashExchangeAccounts> GetAccountsAsync(string? storeId);
    Task CancelAsync(string id, string reason);
    Task<CashExchange?> GetByIdAsync(string id);
}
