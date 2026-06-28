using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Cash ↔ Online exchanges (gave cash / received online, or vice versa).</summary>
public interface ICashExchangeService
{
    Task<CashExchange?> CreateAsync(CreateExchangeRequest request);
    Task<PagedResponse<CashExchange>> ListAsync(
        string? storeId = null, string? direction = null, int page = 1, int limit = 30);
    Task<CashExchange?> GetByIdAsync(string id);
}
