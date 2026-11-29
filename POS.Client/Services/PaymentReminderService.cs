using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class PaymentReminderService : IPaymentReminderService
{
    private const string BasePath = "payment-reminders";

    private readonly HttpClient _http;

    // Server validation (Zod) rejects JSON null — omit unset optional members.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PaymentReminderService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<OverdueCustomer>> GetOverdueAsync(decimal? minAmount = null, int? minDays = null)
    {
        var url = HttpQuery.Build($"{BasePath}/overdue", new Dictionary<string, object?>
        {
            ["minAmount"] = minAmount?.ToString(CultureInfo.InvariantCulture),
            ["minDays"] = minDays?.ToString(CultureInfo.InvariantCulture),
        });
        var resp = await _http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<List<OverdueCustomer>>>();
        return parsed?.Data ?? new List<OverdueCustomer>();
    }

    public async Task<SendReminderResult> SendAsync(string partyId)
    {
        var resp = await _http.PostAsJsonAsync($"{BasePath}/send", new SendReminderRequest { PartyId = partyId }, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<SendReminderResult>>();
        return parsed?.Data ?? new SendReminderResult();
    }

    public async Task<SendBulkRemindersResult> SendBulkAsync(SendBulkRemindersRequest request)
    {
        var resp = await _http.PostAsJsonAsync($"{BasePath}/send-bulk", request, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<SendBulkRemindersResult>>();
        return parsed?.Data ?? new SendBulkRemindersResult();
    }

    public async Task<PaymentReminderHistoryPage> GetHistoryAsync(string? partyId = null, int page = 1, int limit = 30)
    {
        var url = HttpQuery.Build($"{BasePath}/history", new Dictionary<string, object?>
        {
            ["partyId"] = partyId,
            ["page"] = page,
            ["limit"] = limit,
        });
        var resp = await _http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PaymentReminderHistoryPage>>();
        return parsed?.Data ?? new PaymentReminderHistoryPage();
    }
}
