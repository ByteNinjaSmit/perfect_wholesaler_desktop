using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Audit-log API client connecting to /audit-logs endpoints.</summary>
public sealed class AuditLogService : IAuditLogService
{
    private readonly HttpClient _http;

    public AuditLogService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<PagedResponse<AuditLogListItem>> ListAsync(AuditLogQuery query)
    {
        var dict = new Dictionary<string, object?>
        {
            ["page"] = query.Page,
            ["limit"] = query.Limit,
            ["sort"] = query.Sort,
            ["from"] = query.From?.ToString("yyyy-MM-dd"),
            ["to"] = query.To?.ToString("yyyy-MM-dd"),
            ["storeId"] = query.StoreId,
            ["userId"] = query.UserId,
            ["action"] = query.Action,
            ["category"] = query.Category,
            ["entityType"] = query.EntityType,
            ["entityId"] = query.EntityId,
            ["search"] = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
        };

        var url = HttpQuery.Build("audit-logs", dict);
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<AuditLogListItem>>(url);
        if (resp == null) return new PagedResponse<AuditLogListItem>();

        return new PagedResponse<AuditLogListItem>
        {
            Items = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page = resp.Pagination.Page,
            PageSize = resp.Pagination.Limit == 0 ? query.Limit : resp.Pagination.Limit,
        };
    }

    public async Task<AuditLogDetail?> GetByIdAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var resp = await _http.GetFromJsonAsync<ApiResponse<AuditLogDetail>>($"audit-logs/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<AuditMetaResponse?> GetMetaAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<AuditMetaResponse>>("audit-logs/meta");
        return resp?.Data;
    }
}
