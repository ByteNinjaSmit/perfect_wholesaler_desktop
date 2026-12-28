using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class PaymentCorrectionService : IPaymentCorrectionService
{
    private const string Root = "payment-corrections";
    private readonly HttpClient _http;

    public PaymentCorrectionService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public Task<List<CorrectionType>> GetTypesAsync() =>
        ApiReader.GetAsync<List<CorrectionType>>(_http, $"{Root}/types");

    public Task<PagedResponse<CorrectionBill>> ListBillsAsync(CorrectionQuery query, int page, int limit)
    {
        var parameters = Parameters(query, page, limit);
        parameters["tender"] = query.Tender;
        return ApiReader.GetPageAsync<CorrectionBill>(_http, HttpQuery.Build($"{Root}/bills", parameters), page, limit);
    }

    public Task<CorrectionBillDetail> GetBillAsync(string type, string id) =>
        ApiReader.GetAsync<CorrectionBillDetail>(_http, BillUrl(type, id));

    public async Task<CorrectionBillDetail> SaveAsync(string type, string id, SavePaymentCorrectionRequest request) =>
        await ApiReader.DataAsync<CorrectionBillDetail>(await _http.PostAsJsonAsync(BillUrl(type, id), request));

    public Task<PagedResponse<CorrectionHistoryRow>> ListHistoryAsync(CorrectionQuery query, int page, int limit) =>
        ApiReader.GetPageAsync<CorrectionHistoryRow>(_http, HttpQuery.Build(Root, Parameters(query, page, limit)), page, limit);

    private static string BillUrl(string type, string id) =>
        $"{Root}/bills/{Uri.EscapeDataString(type)}/{Uri.EscapeDataString(id)}";

    private static Dictionary<string, object?> Parameters(CorrectionQuery query, int page, int limit) => new()
    {
        ["type"] = query.Type,
        ["search"] = query.Search,
        ["storeId"] = query.StoreId,
        ["dateFrom"] = query.DateFrom,
        ["dateTo"] = query.DateTo,
        ["page"] = page,
        ["limit"] = limit,
    };
}
