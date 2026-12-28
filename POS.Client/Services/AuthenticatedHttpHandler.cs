using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Attaches the Bearer token to every outgoing request and transparently
/// recovers from token expiry: on a 401 it refreshes the access token (once,
/// single-flight via <see cref="IAuthService.RefreshTokenAsync"/>) and replays
/// the original request.
///
/// IMPORTANT: an <see cref="HttpRequestMessage"/> can only be sent once — its
/// content stream is consumed on send. So we buffer a clone BEFORE the first
/// send and replay the clone, otherwise POST/PUT bodies (e.g. saving a sale)
/// would be resent empty or throw, making saves silently fail after expiry.
/// </summary>
public class AuthenticatedHttpHandler : DelegatingHandler
{
    private const string ClientHeaderName = "X-Client";
    private const string ClientName = "desktop";

    // "desktop/2.4.2" - lets the server's request context (audit log) tell clients apart.
    private static readonly string ClientHeaderValue =
        $"{ClientName}/{typeof(AuthenticatedHttpHandler).Assembly.GetName().Version?.ToString(3) ?? "0.0.0"}";

    private readonly IAuthService _authService;

    public AuthenticatedHttpHandler(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Tells the server which app and version sent the request.</summary>
    internal static void StampClient(HttpRequestMessage request)
    {
        request.Headers.Remove(ClientHeaderName);
        request.Headers.TryAddWithoutValidation(ClientHeaderName, ClientHeaderValue);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Remember the exact token this request carried so the refresh layer can
        // tell whether a parallel request already rotated it (single-flight guard).
        var tokenUsed = _authService.Token;
        if (!string.IsNullOrEmpty(tokenUsed))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenUsed);

        StampClient(request);

        // Buffer a replayable copy before the body is consumed by the first send.
        var retryClone = await CloneRequestAsync(request).ConfigureAwait(false);

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            var refreshed = await _authService.RefreshTokenAsync(tokenUsed).ConfigureAwait(false);
            if (refreshed && !string.IsNullOrEmpty(_authService.Token))
            {
                response.Dispose();
                retryClone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                response = await base.SendAsync(retryClone, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                retryClone.Dispose();
            }
        }
        else
        {
            retryClone.Dispose();
        }

        return response;
    }

    // Deep-copies a request (method, uri, headers, options and a buffered body)
    // so it can be sent a second time after a token refresh.
    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
        };

        if (request.Content != null)
        {
            var buffer = new MemoryStream();
            await request.Content.CopyToAsync(buffer).ConfigureAwait(false);
            buffer.Position = 0;

            var clonedContent = new StreamContent(buffer);
            foreach (var header in request.Content.Headers)
                clonedContent.Headers.TryAddWithoutValidation(header.Key, header.Value);
            clone.Content = clonedContent;
        }

        foreach (var header in request.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        foreach (var option in request.Options)
            ((IDictionary<string, object?>)clone.Options).TryAdd(option.Key, option.Value);

        return clone;
    }
}
