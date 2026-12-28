using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>The super admin's view of every computer (/devices). Failures throw with the server's message.</summary>
public interface IDeviceMonitorService
{
    Task<DeviceList> ListAsync();
    Task<DeviceDetail> GetAsync(string id);
    Task RenameAsync(string id, string label);
    Task RemoveAsync(string id);
}

public sealed class DeviceMonitorService : IDeviceMonitorService
{
    private readonly HttpClient _http;

    public DeviceMonitorService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public Task<DeviceList> ListAsync() => ApiReader.GetAsync<DeviceList>(_http, DeviceMonitorConstants.Route);

    public Task<DeviceDetail> GetAsync(string id) => ApiReader.GetAsync<DeviceDetail>(_http, Url(id));

    public async Task RenameAsync(string id, string label) =>
        await CashBankService.EnsureSuccessAsync(await _http.PatchAsJsonAsync(Url(id), new { label }));

    public async Task RemoveAsync(string id) =>
        await CashBankService.EnsureSuccessAsync(await _http.DeleteAsync(Url(id)));

    private static string Url(string id) => $"{DeviceMonitorConstants.Route}/{Uri.EscapeDataString(id)}";
}
