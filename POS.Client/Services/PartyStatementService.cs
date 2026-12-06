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

public class PartyStatementService : IPartyStatementService
{
    private const string StatementSegment = "statement";
    private const string PdfSegment = "pdf";
    private const string WhatsAppSegment = "whatsapp";
    private const string SettleSegment = "settle";

    private readonly HttpClient _http;

    // Server validation (Zod) rejects JSON null — omit unset optional members.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PartyStatementService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string StatementPath(string partyId) =>
        $"{PartyStatementConstants.BasePath}/{Uri.EscapeDataString(partyId)}/{StatementSegment}";

    // A bare yyyy-MM-dd is a whole local day on the server (from = start of day, to = end of day).
    private static string WithRange(string path, DateTime from, DateTime to) =>
        HttpQuery.Build(path, new Dictionary<string, object?>
        {
            ["from"] = from.ToString(PartyStatementConstants.ApiDateFormat),
            ["to"] = to.ToString(PartyStatementConstants.ApiDateFormat),
        });

    public async Task<PartyStatement> GetStatementAsync(string partyId, DateTime from, DateTime to)
    {
        var resp = await _http.GetAsync(WithRange(StatementPath(partyId), from, to));
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PartyStatement>>();
        return parsed?.Data ?? new PartyStatement();
    }

    public async Task<(bool Success, string Message)> SettleAsync(string partyId, SettleSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync(
            $"{PartyStatementConstants.BasePath}/{Uri.EscapeDataString(partyId)}/{SettleSegment}", request, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<JsonElement>>();
        return (parsed?.Success ?? true, parsed?.Message ?? string.Empty);
    }

    public async Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to)
    {
        var resp = await _http.GetAsync(WithRange($"{StatementPath(partyId)}/{PdfSegment}", from, to));
        await CashBankService.EnsureSuccessAsync(resp);
        return await resp.Content.ReadAsByteArrayAsync();
    }

    public async Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to)
    {
        var body = new PartyStatementWhatsAppRequest
        {
            From = from.ToString(PartyStatementConstants.ApiDateFormat),
            To = to.ToString(PartyStatementConstants.ApiDateFormat),
        };
        var resp = await _http.PostAsJsonAsync($"{StatementPath(partyId)}/{WhatsAppSegment}", body, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PartyStatementWhatsAppResult>>();
        return parsed?.Data ?? new PartyStatementWhatsAppResult();
    }
}
