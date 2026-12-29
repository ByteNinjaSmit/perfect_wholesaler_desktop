using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Reports ▸ Credit Statement (/reports/credit-statement). Every call throws with the server's message on failure,
/// so the screen can show it with a Retry instead of an empty list.
/// </summary>
public interface ICreditStatementService
{
    Task<CreditStatementResult> GetAsync(CreditStatementQuery query);
    Task<CreditAccountDetail> GetAccountAsync(CreditAccountQuery query);
    Task<CreditHistoryResult> GetHistoryAsync(CreditHistoryQuery query);
    Task<CreditStats> GetStatsAsync(CreditStatsQuery query);

    /// <summary>One receipt from a customer across all their unpaid bills (the server settles the oldest first).</summary>
    Task<ApiResponse<CreditReceiveResult>> ReceiveFromCustomerAsync(string key, SettleSaleRequest request);
}
