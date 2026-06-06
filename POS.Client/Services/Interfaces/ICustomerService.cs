using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface ICustomerService
{
    Task<List<Customer>> SearchAsync(string query);
    Task<Customer?> GetByIdAsync(int id);
    Task<Customer?> GetByMobileAsync(string mobile);
    Task<PagedResponse<Customer>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<ApiResponse<Customer>> CreateAsync(Customer customer);
    Task<ApiResponse<Customer>> UpdateAsync(Customer customer);
}
