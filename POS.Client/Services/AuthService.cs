using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class AuthService : IAuthService
{
    private readonly IHttpClientFactory _factory;
    private string? _token;
    private string? _refreshToken;

    public bool IsAuthenticated => !string.IsNullOrEmpty(_token) && CurrentUser != null;
    public string? Token => _token;
    public UserInfo? CurrentUser { get; private set; }
    public event EventHandler<UserInfo?>? AuthStateChanged;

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
                    ? "Invalid email or password."
                    : $"Login failed ({(int)loginResponse.StatusCode}).";
                return new AuthResponse { Success = false, Message = msg };
            }

            var loginResult = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<TokenPair>>();
            if (loginResult?.Data is null)
                return new AuthResponse { Success = false, Message = loginResult?.Message ?? "Server returned no token." };

            _token = loginResult.Data.AccessToken;
            _refreshToken = loginResult.Data.RefreshToken;
            CredentialStore.Save(_token, _refreshToken, request.Email);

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
                        Email       = request.Email,
                        FullName    = meResult.Data.Staff?.Name ?? request.Email,
                        Role        = meResult.Data.RoleName,
                        FirmName    = "Perfect Wholesaler",
                        StoreId     = meResult.Data.Store?.Id ?? meResult.Data.Staff?.StoreId,
                        StoreName   = meResult.Data.Store?.Name,
                    };
                }
            }

            // Fallback — still let user in even if /me call fails
            user ??= new UserInfo
            {
                Email    = request.Email,
                FullName = request.Email,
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

    public async Task<bool> RefreshTokenAsync()
    {
        if (string.IsNullOrEmpty(_refreshToken)) return false;

        try
        {
            var http = _factory.CreateClient("POSAuth");
            var body = new RefreshRequest { RefreshToken = _refreshToken };
            var response = await http.PostAsJsonAsync("auth/refresh", body);
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TokenPair>>();

            if (result?.Data is null || string.IsNullOrEmpty(result.Data.AccessToken))
            {
                Logout();
                return false;
            }

            _token = result.Data.AccessToken;
            _refreshToken = result.Data.RefreshToken;
            CredentialStore.Save(_token, _refreshToken, CurrentUser?.Email ?? "");
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TryRestoreSessionAsync()
    {
        var (accessToken, refreshToken, email) = CredentialStore.Load();
        if (string.IsNullOrEmpty(accessToken)) return false;

        _token = accessToken;
        _refreshToken = refreshToken;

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
                Email     = email,
                FullName  = meResult.Data.Staff?.Name ?? email,
                Role      = meResult.Data.RoleName,
                FirmName  = "Perfect Wholesaler",
                StoreId   = meResult.Data.Store?.Id ?? meResult.Data.Staff?.StoreId,
                StoreName = meResult.Data.Store?.Name,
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
        CurrentUser = null;
        CredentialStore.Clear();
        AuthStateChanged?.Invoke(this, null);
    }
}
