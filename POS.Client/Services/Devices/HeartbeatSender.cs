using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>
/// Posts a heartbeat on the plain "POSAuth" client with the token it is given: the authenticated client
/// would end the session on a refused refresh, and a background signal must never do that.
/// </summary>
public sealed class HeartbeatSender : IHeartbeatSender
{
    /// <summary>The server rejects JSON null.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IHttpClientFactory _factory;

    public HeartbeatSender(IHttpClientFactory factory) => _factory = factory;

    public async Task<HeartbeatResponse> SendAsync(HeartbeatRequest request, string token, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, DeviceMonitorConstants.HeartbeatRoute)
        {
            Content = JsonContent.Create(request, options: JsonOptions),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        AuthenticatedHttpHandler.StampClient(message);

        using var response = await _factory.CreateClient("POSAuth").SendAsync(message, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized) return new HeartbeatResponse(true, null);
        if (!response.IsSuccessStatusCode) return default; // older server (404) or an error: try again later

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<HeartbeatReply>>(ct).ConfigureAwait(false);
        return new HeartbeatResponse(false, body?.Data?.NextInMs);
    }
}
