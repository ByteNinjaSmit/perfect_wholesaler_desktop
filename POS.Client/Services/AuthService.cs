using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class AuthService : IAuthService
{
    private readonly IHttpClientFactory _factory;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string? _token;
    private string? _refreshToken;
    // Kept apart from CurrentUser: a token refresh during session restore must
    // persist the username before CurrentUser exists.
    private string _username = string.Empty;

    public bool IsAuthenticated => !string.IsNullOrEmpty(_token) && CurrentUser != null;
    public string? Token => _token;
    public UserInfo? CurrentUser { get; private set; }
    public event EventHandler<UserInfo?>? AuthStateChanged;

    // Raised when an active session can no longer be refreshed (refresh token
    // rejected/expired). The UI listens to this to force the user back to login
    // instead of leaving them clicking buttons that silently 401.
    public event EventHandler? SessionExpired;

    public AuthService(IHttpClientFactory factory)
    {
        _factory = factory;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        try
        {
            // Step 1 — get tokens
            var http = _factory.CreateClient("POSAuth");
            var loginResponse = await http.PostAsJsonAsync("auth/login", request);

            if (!loginResponse.IsSuccessStatusCode)
            {
                var body = await loginResponse.Content.ReadAsStringAsync();
                var msg = loginResponse.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    ? "Invalid username or password."
                    : loginResponse.StatusCode == System.Net.HttpStatusCode.BadRequest
                        ? "Enter a valid username and password."
                        : $"Login failed ({(int)loginResponse.StatusCode}).";
                return new AuthResponse { Success = false, Message = msg };
            }

            var loginResult = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<TokenPair>>();
            if (loginResult?.Data is null)
                return new AuthResponse { Success = false, Message = loginResult?.Message ?? "Server returned no token." };

            _token = loginResult.Data.AccessToken;
            _refreshToken = loginResult.Data.RefreshToken;
            _username = request.Username;
            CredentialStore.Save(_token, _refreshToken, _username);

            // Step 2 — fetch user info from /auth/me/permissions
            // "POS" client auto-attaches the Bearer token via AuthenticatedHttpHandler
            var meHttp = _factory.CreateClient("POS");
            var meResponse = await meHttp.GetAsync("auth/me/permissions");

            UserInfo? user = null;
            if (meResponse.IsSuccessStatusCode)
            {
                var meResult = await meResponse.Content.ReadFromJsonAsync<ApiResponse<MeResponse>>();
                if (meResult?.Data != null)
                {
                    user = new UserInfo
                    {
                        Username    = request.Username,
                        FullName    = meResult.Data.Staff?.Name ?? request.Username,
                        Role        = meResult.Data.RoleName,
                        FirmName    = "Perfect Wholesaler",
                        StoreId     = meResult.Data.Store?.Id ?? meResult.Data.Staff?.StoreId,
                        StoreName   = meResult.Data.Store?.Name,
                        Permissions = meResult.Data.Permissions,
                    };
                }
            }

            // Fallback — still let user in even if /me call fails
            user ??= new UserInfo
            {
                Username = request.Username,
                FullName = request.Username,
                Role     = "Staff",
                FirmName = "Perfect Wholesaler",
            };

            CurrentUser = user;
            AuthStateChanged?.Invoke(this, CurrentUser);

            return new AuthResponse
            {
                Success       = true,
                Token         = _token,
                RefreshToken  = _refreshToken,
                User          = CurrentUser,
            };
        }
        catch (HttpRequestException)
        {
            return new AuthResponse { Success = false, Message = "Cannot connect to server. Check your connection." };
        }
        catch (TaskCanceledException)
        {
            return new AuthResponse { Success = false, Message = "Request timed out. Server may be down." };
        }
    }

    public async Task<bool> RefreshTokenAsync(string? failedToken = null)
    {
        if (string.IsNullOrEmpty(_refreshToken))
        {
            FailSession();
            return false;
        }

        // Single-flight: many requests can 401 at once (parallel screen loads,
        // e.g. Dead Stock fires overview + entries together). Only ONE may call
        // /auth/refresh — the server rotates the refresh token on each use, so a
        // second concurrent refresh would present an already-rotated (now invalid)
        // token and kill an otherwise-healthy session.
        //
        // The guard compares against the token that the *failed request* carried
        // (failedToken), NOT _token at entry: by the time a piggy-backing caller
        // reaches here, _token may already hold the freshly-refreshed value, so
        // an entry-time snapshot would wrongly match and trigger a second refresh.
        await _refreshLock.WaitAsync();
        try
        {
            // Another caller already refreshed while we waited on the lock —
            // the current token differs from the one our request used, so reuse it.
            if (!string.IsNullOrEmpty(_token)
                && failedToken != null
                && !string.Equals(_token, failedToken, StringComparison.Ordinal))
                return true;

            var http = _factory.CreateClient("POSAuth");
            var body = new RefreshRequest { RefreshToken = _refreshToken! };

            HttpResponseMessage response;
            try
            {
                response = await http.PostAsJsonAsync("auth/refresh", body);
            }
            catch (HttpRequestException)
            {
                // Network blip — keep the session; let the caller surface a
                // connection error rather than logging the user out.
                return false;
            }
            catch (TaskCanceledException)
            {
                return false;
            }

            if (!response.IsSuccessStatusCode)
            {
                // Refresh token itself was rejected → session is truly dead.
                FailSession();
                return false;
            }

            TokenPair? tokens;
            try
            {
                tokens = (await response.Content.ReadFromJsonAsync<ApiResponse<TokenPair>>())?.Data;
            }
            catch
            {
                FailSession();
                return false;
            }

            if (tokens is null || string.IsNullOrEmpty(tokens.AccessToken))
            {
                FailSession();
                return false;
            }

            _token = tokens.AccessToken;
            _refreshToken = tokens.RefreshToken;
            CredentialStore.Save(_token, _refreshToken, _username);
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    // Clears the session and notifies listeners. SessionExpired only fires if a
    // user was actually signed in, so a failed silent restore at startup (no
    // user yet) doesn't pop a spurious "session expired" dialog.
    private void FailSession()
    {
        bool wasSignedIn = CurrentUser != null;
        Logout();
        if (wasSignedIn)
            SessionExpired?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> TryRestoreSessionAsync()
    {
        var (accessToken, refreshToken, username) = CredentialStore.Load();
        if (string.IsNullOrEmpty(accessToken)) return false;

        _token = accessToken;
        _refreshToken = refreshToken;
        _username = username;

        try
        {
            var meHttp = _factory.CreateClient("POS");
            var meResponse = await meHttp.GetAsync("auth/me/permissions");

            if (meResponse.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                var refreshed = await RefreshTokenAsync();
                if (!refreshed) return false;

                meHttp = _factory.CreateClient("POS");
                meResponse = await meHttp.GetAsync("auth/me/permissions");
                if (!meResponse.IsSuccessStatusCode) { Logout(); return false; }
            }
            else if (!meResponse.IsSuccessStatusCode)
            {
                Logout();
                return false;
            }

            var meResult = await meResponse.Content.ReadFromJsonAsync<ApiResponse<MeResponse>>();
            if (meResult?.Data is null) { Logout(); return false; }

            CurrentUser = new UserInfo
            {
                Username    = username,
                FullName    = meResult.Data.Staff?.Name ?? username,
                Role        = meResult.Data.RoleName,
                FirmName    = "Perfect Wholesaler",
                StoreId     = meResult.Data.Store?.Id ?? meResult.Data.Staff?.StoreId,
                StoreName   = meResult.Data.Store?.Name,
                Permissions = meResult.Data.Permissions,
            };
            AuthStateChanged?.Invoke(this, CurrentUser);
            return true;
        }
        catch
        {
            Logout();
            return false;
        }
    }

    public void Logout()
    {
        _token = null;
        _refreshToken = null;
        _username = string.Empty;
        CurrentUser = null;
        CredentialStore.Clear();
        AuthStateChanged?.Invoke(this, null);
    }
}
