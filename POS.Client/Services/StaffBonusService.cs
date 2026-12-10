using System.Globalization;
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

public class StaffBonusService : IStaffBonusService
{
    private const string DayFormat = "yyyy-MM-dd";
    private readonly HttpClient _http;

    // The server's validation rejects JSON null for optional fields.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public StaffBonusService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<PaginatedApiResponse<StaffBonusRecord>> GetBonusesAsync(
        DateTime from, DateTime to, string? staffId = null, string? method = null)
    {
        var url = HttpQuery.Build(StaffBonusConstants.Endpoint, new()
        {
            ["from"] = from.ToString(DayFormat, CultureInfo.InvariantCulture),
            ["to"] = to.ToString(DayFormat, CultureInfo.InvariantCulture),
            ["staffId"] = staffId,
            ["method"] = method,
            ["limit"] = StaffBonusConstants.PageSize,
        });
        var http = await _http.GetAsync(url);
        var resp = await http.Content.ReadFromJsonAsync<PaginatedApiResponse<StaffBonusRecord>>();
        if (resp is not { Success: true })
            throw new InvalidOperationException(resp?.Message ?? "Could not load staff bonuses.");
        return resp;
    }

    public async Task<BonusInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo)
    {
        var url = HttpQuery.Build(StaffBonusConstants.InvoicePreviewEndpoint,
            new() { ["staffId"] = staffId, ["invoiceNo"] = invoiceNo });
        var http = await _http.GetAsync(url);
        var resp = await http.Content.ReadFromJsonAsync<ApiResponse<BonusInvoicePreview>>();
        if (resp is { Success: false }) throw new InvalidOperationException(resp.Message);
        return resp?.Data;
    }

    public async Task<ApiResponse<StaffBonusRecord>> GiveAsync(GiveStaffBonusRequest request)
    {
        var resp = await _http.PostAsJsonAsync(StaffBonusConstants.Endpoint, request, WriteOpts);
        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<StaffBonusRecord>>();
        if (result == null) return new ApiResponse<StaffBonusRecord> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)resp.StatusCode;
        return result;
    }
}
