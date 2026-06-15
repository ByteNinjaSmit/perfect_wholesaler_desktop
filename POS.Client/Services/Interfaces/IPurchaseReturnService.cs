using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IPurchaseReturnService
{
    // Fast reference search over purchases that still have returnable stock.
    Task<List<PurchaseForReturn>> GetEligiblePurchasesAsync(string? search, int limit = 20);

    // Full original purchase (items enriched with returnedQty / remainingQty).
    Task<PurchaseForReturn?> GetPurchaseForReturnAsync(string purchaseId);

    // Create a purchase return (debit note).
    Task<ApiResponse<PurchaseReturnDetail>> CreateAsync(CreatePurchaseReturnRequest request);

    // Right-panel list of returns within a date window.
    Task<PagedResponse<PurchaseReturnListItem>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);

    // Full detail for view / edit / reprint.
    Task<PurchaseReturnDetail?> GetByIdAsync(string id);

    // Metadata edit (reference, date, reason, notes, settlement, category).
    Task<ApiResponse<PurchaseReturnDetail>> UpdateAsync(string id, UpdatePurchaseReturnRequest request);

    // Cancel a return (restores supplier-side stock).
    Task<ApiResponse<object>> CancelAsync(string id);
}
