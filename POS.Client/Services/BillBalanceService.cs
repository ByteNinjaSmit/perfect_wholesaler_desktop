using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class BillBalanceService : IBillBalanceService
{
    private readonly HttpClient _http;

    public BillBalanceService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<BillBalance> GetAsync(string docType, string documentId)
    {
        try
        {
            using var timeout = new CancellationTokenSource(BillBalanceConstants.Timeout);
            var url = $"{BillBalanceConstants.Route}?docType={Uri.EscapeDataString(docType)}&docId={Uri.EscapeDataString(documentId)}";
            using var response = await _http.GetAsync(url, timeout.Token);
            if (response.StatusCode == HttpStatusCode.Forbidden)
                return BillBalance.Unavailable(BillBalanceConstants.ReasonForbidden);
            if (!response.IsSuccessStatusCode)
                return BillBalance.Unavailable(BillBalanceConstants.ReasonUnreachable);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<BillBalance>>(cancellationToken: timeout.Token);
            return body?.Data ?? BillBalance.Unavailable(BillBalanceConstants.ReasonUnreachable);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"Bill balance lookup failed: {ex.Message}");
            return BillBalance.Unavailable(BillBalanceConstants.ReasonUnreachable);
        }
    }
}
