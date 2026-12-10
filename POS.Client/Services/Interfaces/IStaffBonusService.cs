using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IStaffBonusService
{
    Task<PaginatedApiResponse<StaffBonusRecord>> GetBonusesAsync(
        DateTime from, DateTime to, string? staffId = null, string? method = null);

    /// <summary>Throws with the server's message when the invoice cannot be used.</summary>
    Task<BonusInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo);

    Task<ApiResponse<StaffBonusRecord>> GiveAsync(GiveStaffBonusRequest request);
}
