using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IStaffSettlementService
{
    Task<List<StaffBalance>> GetBalancesAsync(string? search = null, bool onlyOpen = false);
    Task<List<StaffSettlementRecord>> GetSettlementsAsync(string staffId);
    Task<StaffGoodsInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo);
    Task<ApiResponse<StaffSettlementRecord>> CreateAsync(CreateStaffSettlementRequest request);
}
