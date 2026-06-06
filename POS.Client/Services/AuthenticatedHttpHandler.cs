using System.Net.Http;
using System.Net.Http.Headers;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class AuthenticatedHttpHandler : DelegatingHandler
{
    private readonly IAuthService _authService;

    public AuthenticatedHttpHandler(IAuthService authService)
    {
        _authService = authService;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(_authService.Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var refreshed = await _authService.RefreshTokenAsync();
            if (refreshed && !string.IsNullOrEmpty(_authService.Token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                response = await base.SendAsync(request, cancellationToken);
            }
        }

        return response;
    }
}
