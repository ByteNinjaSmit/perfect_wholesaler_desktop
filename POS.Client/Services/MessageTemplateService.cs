using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public sealed class MessageTemplateService : IMessageTemplateService
{
    private readonly HttpClient _http;

    public MessageTemplateService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<MessageTemplate>?> GetAllAsync()
    {
        using var resp = await _http.GetAsync(MessagingConstants.TemplatesEndpoint);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null;
        return await ApiReader.DataAsync<List<MessageTemplate>>(resp);
    }

    public async Task SaveAsync(string? id, SaveMessageTemplateRequest request)
    {
        using var resp = id == null
            ? await _http.PostAsJsonAsync(MessagingConstants.TemplatesEndpoint, request)
            : await _http.PutAsJsonAsync(Item(id), request);
        await CashBankService.EnsureSuccessAsync(resp);
    }

    public async Task DeleteAsync(string id)
    {
        using var resp = await _http.DeleteAsync(Item(id));
        await CashBankService.EnsureSuccessAsync(resp);
    }

    private static string Item(string id) => $"{MessagingConstants.TemplatesEndpoint}/{Uri.EscapeDataString(id)}";
}
