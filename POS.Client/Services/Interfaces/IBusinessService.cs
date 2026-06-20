using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IBusinessService
{
    Task<Business?> GetAsync();
    Task<ApiResponse<Business>> UpdateAsync(BusinessUpdateRequest request);
}
