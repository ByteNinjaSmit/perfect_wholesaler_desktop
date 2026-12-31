using System.Net.Http;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffOverviewService : IStaffOverviewService
{
    private readonly HttpClient _http;

    public StaffOverviewService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public Task<StaffOverview> GetAsync(string? storeId, string status) =>
        ApiReader.GetAsync<StaffOverview>(_http, HttpQuery.Build("staff/overview", new()
        {
            ["storeId"] = storeId,
            ["status"] = status,
        }));
}
