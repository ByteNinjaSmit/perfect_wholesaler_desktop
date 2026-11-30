using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Calls GET /dashboard/kpis (sales / collections / purchases / debtors / stock KPIs).</summary>
public class DashboardKpiService : IDashboardKpiService
{
    private const string Endpoint = "dashboard/kpis";

    private readonly HttpClient _http;

    public DashboardKpiService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<DashboardKpis?> GetKpisAsync(string? storeId, CancellationToken ct = default)
    {
        var url = string.IsNullOrWhiteSpace(storeId)
            ? Endpoint
            : $"{Endpoint}?storeId={Uri.EscapeDataString(storeId)}";

        using var resp = await _http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode) return null;

        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<DashboardKpis>>(cancellationToken: ct);
        return body is { Success: true } ? body.Data : null;
    }
}
