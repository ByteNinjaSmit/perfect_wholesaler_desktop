using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffSettlementService : IStaffSettlementService
{
    private readonly HttpClient _http;

    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public StaffSettlementService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<List<StaffBalance>> GetBalancesAsync(string? search = null, bool onlyOpen = false)
    {
        var url = HttpQuery.Build(StaffSettlementConstants.BalancesEndpoint, new()
        {
            ["search"] = search,
            ["onlyOpen"] = onlyOpen ? "true" : null,
        });
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<StaffBalance>>>(url);
        return resp?.Data ?? new List<StaffBalance>();
    }

    public async Task<List<StaffSettlementRecord>> GetSettlementsAsync(string staffId)
    {
        var url = HttpQuery.Build(StaffSettlementConstants.Endpoint, new() { ["staffId"] = staffId, ["limit"] = 50 });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<StaffSettlementRecord>>(url);
        return resp?.Data ?? new List<StaffSettlementRecord>();
    }

    public async Task<StaffGoodsInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo)
    {
        var url = HttpQuery.Build(StaffSettlementConstants.InvoicePreviewEndpoint,
            new() { ["staffId"] = staffId, ["invoiceNo"] = invoiceNo });
        var http = await _http.GetAsync(url);
        var resp = await http.Content.ReadFromJsonAsync<ApiResponse<StaffGoodsInvoicePreview>>();
        if (resp is { Success: false }) throw new InvalidOperationException(resp.Message);
        return resp?.Data;
    }

    public Task<ApiResponse<StaffSettlementRecord>> CreateAsync(CreateStaffSettlementRequest request) =>
        PostAsync(StaffSettlementConstants.Endpoint, request);

    public Task<ApiResponse<StaffSettlementRecord>> ReceiveAsync(CreateStaffSettlementRequest request) =>
        PostAsync(StaffSettlementConstants.ReceiveEndpoint, request);

    private async Task<ApiResponse<StaffSettlementRecord>> PostAsync(string url, CreateStaffSettlementRequest request)
    {
        var resp = await _http.PostAsJsonAsync(url, request, WriteOpts);
        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<StaffSettlementRecord>>();
        if (result == null) return new ApiResponse<StaffSettlementRecord> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)resp.StatusCode;
        return result;
    }
}
