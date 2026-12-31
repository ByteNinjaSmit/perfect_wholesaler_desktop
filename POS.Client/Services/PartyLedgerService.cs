using System.Net;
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
/// <c>/ledger/accounts</c> and <c>/ledger/parties/:partyId/ledger*</c>. A server that does not know these routes
/// yet answers "not found"; the older statement endpoints are used then (<see cref="LegacyPartyLedger"/>).
/// </summary>
public class PartyLedgerService : IPartyLedgerService
{
    private const string PdfSegment = "pdf";
    private const string WhatsAppSegment = "whatsapp";

    private readonly HttpClient _http;
    private readonly LegacyPartyLedger _older;

    // Server validation (Zod) rejects JSON null — omit unset optional members.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PartyLedgerService(IHttpClientFactory factory, LegacyPartyLedger older)
    {
        _http = factory.CreateClient("POS");
        _older = older;
    }

    private static string LedgerPath(string partyId) =>
        $"{PartyStatementConstants.BasePath}/{Uri.EscapeDataString(partyId)}/{PartyStatementConstants.LedgerSegment}";

    private static string WithRange(string path, DateTime from, DateTime to) =>
        HttpQuery.Build(path, new Dictionary<string, object?>
        {
            ["from"] = from.ToString(PartyStatementConstants.ApiDateFormat),
            ["to"] = to.ToString(PartyStatementConstants.ApiDateFormat),
        });

    public Task<PartyAccountPage> GetAccountsAsync(PartyAccountQuery query) => OrOlderAsync(
        async () =>
        {
            var url = HttpQuery.Build(PartyStatementConstants.AccountsPath, new Dictionary<string, object?>
            {
                ["kind"] = query.Kind,
                ["search"] = query.Search,
                ["filter"] = query.Filter,
                ["sort"] = query.Sort,
                ["page"] = query.Page,
                ["limit"] = query.Limit,
            });
            return await ReadAsync<PartyAccountPage>(await _http.GetAsync(url), "The account list could not be read.");
        },
        () => _older.GetAccountsAsync(query));

    public Task<PartyLedger> GetLedgerAsync(string partyId, DateTime from, DateTime to) => OrOlderAsync(
        async () => await ReadAsync<PartyLedger>(
            await _http.GetAsync(WithRange(LedgerPath(partyId), from, to)), "The ledger could not be loaded."),
        () => _older.GetLedgerAsync(partyId, from, to));

    public Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to) => OrOlderAsync(
        async () =>
        {
            var resp = await _http.GetAsync(WithRange($"{LedgerPath(partyId)}/{PdfSegment}", from, to));
            await CashBankService.EnsureSuccessAsync(resp);
            return NotEmpty(await resp.Content.ReadAsByteArrayAsync());
        },
        async () => NotEmpty(await _older.DownloadPdfAsync(partyId, from, to)));

    public Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to) => OrOlderAsync(
        async () =>
        {
            var body = new PartyStatementWhatsAppRequest
            {
                From = from.ToString(PartyStatementConstants.ApiDateFormat),
                To = to.ToString(PartyStatementConstants.ApiDateFormat),
            };
            var resp = await _http.PostAsJsonAsync($"{LedgerPath(partyId)}/{WhatsAppSegment}", body, WriteOpts);
            return await ReadAsync<PartyStatementWhatsAppResult>(resp, "WhatsApp did not answer. Check before sending again.");
        },
        () => _older.SendWhatsAppAsync(partyId, from, to));

    private static byte[] NotEmpty(byte[] bytes) =>
        bytes.Length > 0 ? bytes : throw new InvalidOperationException("The server returned an empty PDF.");

    // A reply without data is an error, never an empty account.
    private static async Task<T> ReadAsync<T>(HttpResponseMessage resp, string unreadable) where T : class
    {
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return parsed?.Data ?? throw new InvalidOperationException(unreadable);
    }

    private static async Task<T> OrOlderAsync<T>(Func<Task<T>> current, Func<Task<T>> older)
    {
        try { return await current(); }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { return await older(); }
    }
}
