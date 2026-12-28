using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Change how a saved bill was paid. Every method throws <see cref="ApiException"/> on a server error.</summary>
public interface IPaymentCorrectionService
{
    Task<List<CorrectionType>> GetTypesAsync();
    Task<PagedResponse<CorrectionBill>> ListBillsAsync(CorrectionQuery query, int page, int limit);
    Task<CorrectionBillDetail> GetBillAsync(string type, string id);
    Task<CorrectionBillDetail> SaveAsync(string type, string id, SavePaymentCorrectionRequest request);
    Task<PagedResponse<CorrectionHistoryRow>> ListHistoryAsync(CorrectionQuery query, int page, int limit);
}
