using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Financial years are read-only. They advance automatically on 1 April
/// (Indian calendar) — there is no create / start-new / close call.
/// </summary>
public interface IFinancialYearService
{
    Task<List<FinancialYear>> GetAllAsync();
}
