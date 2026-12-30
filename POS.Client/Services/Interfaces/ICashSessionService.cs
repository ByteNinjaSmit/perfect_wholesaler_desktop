using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Cash Tally — daily cash register sessions (open with opening denomination,
/// close with counted denomination vs system-expected cash).
/// </summary>
public interface ICashSessionService
{
    Task<CashSession?> GetActiveAsync(string? storeId = null);
    /// <summary>Today's (IST) session for the store, open or already closed — null if none yet.</summary>
    Task<CashSession?> GetTodayAsync(string? storeId = null);
    Task<CashSession?> OpenAsync(OpenSessionRequest request);
    Task<PagedResponse<CashSession>> ListAsync(
        string? storeId = null, string? status = null, int page = 1, int limit = 30);
    Task<CashSession?> GetByIdAsync(string id);
    Task<SessionPreview?> PreviewAsync(string id);
    /// <summary>Money flow and checks of a session. Older servers answer 404 (see <c>ApiException</c>).</summary>
    Task<CashSessionFlow> GetFlowAsync(string id);
    Task<CashSession?> CloseAsync(string id, CloseSessionRequest request);
}
