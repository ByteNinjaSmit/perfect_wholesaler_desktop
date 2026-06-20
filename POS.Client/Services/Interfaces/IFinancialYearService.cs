using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IFinancialYearService
{
    Task<List<FinancialYear>> GetAllAsync();
    Task<ApiResponse<FinancialYear>> CreateAsync(FinancialYearRequest request);
    Task<ApiResponse<FinancialYear>> StartNewAsync(FinancialYearRequest request);
    Task<ApiResponse<FinancialYear>> CloseAsync(string id);
}
