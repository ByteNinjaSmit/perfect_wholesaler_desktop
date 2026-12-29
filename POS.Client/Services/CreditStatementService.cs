using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>HTTP client of the Credit Statement report.</summary>
public class CreditStatementService : ICreditStatementService
{
    private const string DateFormat = "yyyy-MM-dd";

    // Drop null optional props so blank fields arrive as `undefined` (Zod rejects null).
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;

    public CreditStatementService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public static string BuildListUrl(CreditStatementQuery q) => BuildUrl(CreditStatementConstants.Endpoint,
        ("scope", q.Scope), ("storeId", q.StoreId), ("kind", q.Kind), ("direction", q.Direction), ("status", q.Status),
        ("search", q.Search), ("sort", q.Sort), ("age", Unless(q.Age, CreditStatementFilters.AgeAll)),
        ("minAmount", Money(q.MinAmount)), ("maxAmount", Money(q.MaxAmount)),
        ("idleDays", q.IdleDays?.ToString(CultureInfo.InvariantCulture)),
        ("page", Number(q.Page)), ("limit", Number(q.Limit)));

    public static string BuildStatsUrl(CreditStatsQuery q) => BuildUrl($"{CreditStatementConstants.Endpoint}/stats",
        ("scope", q.Scope), ("storeId", q.StoreId));

    public static string BuildAccountUrl(CreditAccountQuery q) => BuildUrl(
        $"{CreditStatementConstants.Endpoint}/accounts/{Uri.EscapeDataString(q.Kind)}/{Uri.EscapeDataString(q.Id)}",
        ("scope", q.Scope), ("storeId", q.StoreId), ("direction", q.Direction));

    public static string BuildHistoryUrl(CreditHistoryQuery q) => BuildUrl($"{CreditStatementConstants.Endpoint}/history",
        ("scope", q.Scope), ("storeId", q.StoreId), ("kind", q.Kind), ("flow", q.Flow), ("accountId", q.AccountId),
        ("method", Unless(q.Method, CreditStatementFilters.MethodAll)),
        ("dateFrom", Day(q.DateFrom)), ("dateTo", Day(q.DateTo)), ("search", q.Search),
        ("page", Number(q.Page)), ("limit", Number(q.Limit)));

    public static string ReceivePath(string key) =>
        $"{CreditStatementConstants.Endpoint}/customers/{Uri.EscapeDataString(key)}/receive";

    /// <summary>The receive body: the legs, and the note only when one was typed.</summary>
    public static HttpContent ReceiveBody(SettleSaleRequest request) => JsonContent.Create(
        new { legs = request.Legs, note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim() },
        options: WriteOpts);

    public Task<CreditStatementResult> GetAsync(CreditStatementQuery query) =>
        GetDataAsync<CreditStatementResult>(BuildListUrl(query));

    public Task<CreditAccountDetail> GetAccountAsync(CreditAccountQuery query) =>
        GetDataAsync<CreditAccountDetail>(BuildAccountUrl(query));

    public Task<CreditHistoryResult> GetHistoryAsync(CreditHistoryQuery query) =>
        GetDataAsync<CreditHistoryResult>(BuildHistoryUrl(query));

    public Task<CreditStats> GetStatsAsync(CreditStatsQuery query) => GetDataAsync<CreditStats>(BuildStatsUrl(query));

    public async Task<ApiResponse<CreditReceiveResult>> ReceiveFromCustomerAsync(string key, SettleSaleRequest request)
    {
        using var content = ReceiveBody(request);
        using var resp = await _http.PostAsync(ReceivePath(key), content);
        await CashBankService.EnsureSuccessAsync(resp);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<CreditReceiveResult>>()
               ?? new ApiResponse<CreditReceiveResult> { Success = true };
    }

    private async Task<T> GetDataAsync<T>(string url) where T : class
    {
        using var resp = await _http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return parsed?.Data ?? throw new InvalidOperationException("The server sent an empty reply.");
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string? Unless(string value, string defaultValue) => value == defaultValue ? null : value;
    private static string? Money(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Day(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string BuildUrl(string path, params (string Key, string? Value)[] parameters)
    {
        var sb = new StringBuilder(path);
        var separator = '?';
        foreach (var (key, value) in parameters)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            sb.Append(separator).Append(key).Append('=').Append(Uri.EscapeDataString(value.Trim()));
            separator = '&';
        }
        return sb.ToString();
    }
}
