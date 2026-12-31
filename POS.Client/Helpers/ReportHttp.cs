using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Services;

namespace POS.Client.Helpers;

/// <summary>
/// Shared helpers for the report services: builds the common query string from a
/// <see cref="ReportQuery"/> and performs a GET that carries the selected
/// financial year as the <c>X-Financial-Year-Id</c> header (so a single chosen FY
/// scopes the whole result set without mutating the shared HttpClient defaults).
/// </summary>
public static class ReportHttp
{
    public const string FinancialYearHeader = "X-Financial-Year-Id";

    /// <summary>
    /// GET with the FY header that never reads a refusal as "no data": any failure throws with the server's message.
    /// </summary>
    public static async Task<T> GetDataWithFyAsync<T>(this HttpClient http, string url, string? financialYearId)
        where T : class
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(financialYearId))
            req.Headers.TryAddWithoutValidation(FinancialYearHeader, financialYearId);
        using var resp = await http.SendAsync(req);
        return await ApiReader.DataAsync<T>(resp);
    }

    /// <summary>GET a JSON payload, attaching the FY header for this one request when set.</summary>
    public static async Task<T?> GetWithFyAsync<T>(this HttpClient http, string url, string? financialYearId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(financialYearId))
            req.Headers.TryAddWithoutValidation(FinancialYearHeader, financialYearId);

        using var resp = await http.SendAsync(req);
        if (!resp.IsSuccessStatusCode) return default;
        return await resp.Content.ReadFromJsonAsync<T>();
    }

    /// <summary>
    /// Appends the shared report filters using the supplied server param names for the
    /// date range and search field (sales/franchise use dateFrom/dateTo + customer/franchise
    /// search; purchase uses startDate/endDate + referenceNumber search).
    /// </summary>
    public static string AppendCommonFilters(
        this string baseUrl,
        ReportQuery q,
        string dateFromParam,
        string dateToParam,
        bool dateWithTime = false)
    {
        var sb = new StringBuilder(baseUrl);
        sb.Append($"?page={q.Page}&limit={q.PageSize}");

        if (q.From.HasValue)
            sb.Append(dateWithTime
                ? $"&{dateFromParam}={q.From.Value:yyyy-MM-dd}T00:00:00.000"
                : $"&{dateFromParam}={q.From.Value:yyyy-MM-dd}");
        if (q.To.HasValue)
            sb.Append(dateWithTime
                ? $"&{dateToParam}={q.To.Value:yyyy-MM-dd}T23:59:59.999"
                : $"&{dateToParam}={q.To.Value:yyyy-MM-dd}");

        if (!string.IsNullOrWhiteSpace(q.Search))        sb.Append($"&search={Uri.EscapeDataString(q.Search.Trim())}");
        if (!string.IsNullOrWhiteSpace(q.Status))        sb.Append($"&status={Uri.EscapeDataString(q.Status)}");
        if (!string.IsNullOrWhiteSpace(q.BillType))      sb.Append($"&billType={Uri.EscapeDataString(q.BillType)}");
        if (!string.IsNullOrWhiteSpace(q.PaymentMethod)) sb.Append($"&paymentMethod={Uri.EscapeDataString(q.PaymentMethod)}");
        if (!string.IsNullOrWhiteSpace(q.PaymentStatus)) sb.Append($"&paymentStatus={Uri.EscapeDataString(q.PaymentStatus)}");
        if (!string.IsNullOrWhiteSpace(q.StoreId))       sb.Append($"&storeId={Uri.EscapeDataString(q.StoreId)}");

        return sb.ToString();
    }
}
