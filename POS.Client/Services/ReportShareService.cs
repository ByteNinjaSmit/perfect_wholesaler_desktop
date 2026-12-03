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

/// <summary>
/// Calls <c>/reports/share</c>. The server renders the PDF from the same report
/// services the screen shows and queues it to the picked staff; the client only
/// sends the filter bar state + recipient ids (and the FY header).
/// </summary>
public class ReportShareService : IReportShareService
{
    private readonly HttpClient _http;

    // Server validation (Zod) rejects JSON null — omit unset optional members.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public ReportShareService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<ShareRecipientOption>> GetRecipientsAsync(string reportType, string? storeId)
    {
        var url = HttpQuery.Build(ReportShareConstants.RecipientsPath, new Dictionary<string, object?>
        {
            ["reportType"] = reportType,
            ["storeId"] = string.IsNullOrWhiteSpace(storeId) ? null : storeId,
        });
        var resp = await _http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<List<ShareRecipientOption>>>();
        return parsed?.Data ?? new List<ShareRecipientOption>();
    }

    public async Task<ReportShareResult> ShareAsync(ReportShareRequest request, string? financialYearId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, ReportShareConstants.SharePath)
        {
            Content = JsonContent.Create(request, options: WriteOpts),
        };
        if (!string.IsNullOrWhiteSpace(financialYearId))
            msg.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, financialYearId);

        using var resp = await _http.SendAsync(msg);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ReportShareResult>>();
        return parsed?.Data ?? new ReportShareResult();
    }
}
