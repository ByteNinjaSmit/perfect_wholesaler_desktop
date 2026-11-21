using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Client for the ERP audit-log read API (GET /audit-logs).
/// </summary>
public interface IAuditLogService
{
    Task<PagedResponse<AuditLogListItem>> ListAsync(AuditLogQuery query);
    Task<AuditLogDetail?> GetByIdAsync(string id);
    Task<AuditMetaResponse?> GetMetaAsync();
}
