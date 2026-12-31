using System.Net.Http;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffMoneyService : IStaffMoneyService
{
    private readonly HttpClient _http;

    public StaffMoneyService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public Task<StaffMoneyPage> GetAsync(StaffMoneyQuery query, int page, int limit) =>
        ApiReader.GetAsync<StaffMoneyPage>(_http, HttpQuery.Build(StaffMoneyConstants.Endpoint, new()
        {
            ["from"] = AttendanceDayCodes.DayKey(query.From),
            ["to"] = AttendanceDayCodes.DayKey(query.To),
            ["staffId"] = query.StaffId,
            ["kind"] = query.Kind,
            ["storeId"] = query.StoreId,
            ["page"] = page,
            ["limit"] = limit,
        }));
}
