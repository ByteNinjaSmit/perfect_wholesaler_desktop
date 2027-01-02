using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

// Stock transfers: warehouse (central) → store. Mirrors backend /transfers + /warehouse.
public interface ITransferService
{
    // Central warehouse for the business (source of every transfer).
    Task<Warehouse?> GetWarehouseAsync();

    // Paginated transfer history, optionally filtered by status.
    Task<PagedResponse<TransferListItem>> GetTransfersAsync(
        string? status = null,
        string? search = null,
        int page = 1,
        int limit = 30);

    Task<TransferDetail?> GetTransferByIdAsync(string id);

    Task<TransferCreateResult> CreateTransferAsync(CreateTransferRequest request);

    Task DispatchTransferAsync(string id);
    Task CompleteTransferAsync(string id);
    Task CancelTransferAsync(string id);
    /// <summary>Sends all goods of a completed transfer back to the warehouse (head office only).</summary>
    Task ReturnTransferAsync(string id, string reason);
}
