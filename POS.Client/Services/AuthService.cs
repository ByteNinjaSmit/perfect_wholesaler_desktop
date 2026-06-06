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
            var http = _factory.CreateClient("POSAuth");
            var response = await http.PostAsJsonAsync("auth/login", request);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                return new AuthResponse { Success = false, Message = $"Login failed ({(int)response.StatusCode})" };
            }

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
            if (result?.Data is null || !result.Data.Success)
                return new AuthResponse { Success = false, Message = result?.Message ?? "Invalid credentials" };

            _token = result.Data.Token;
            _refreshToken = result.Data.RefreshToken;
            CurrentUser = result.Data.User;
            AuthStateChanged?.Invoke(this, CurrentUser);
            return result.Data;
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
            var response = await http.PostAsJsonAsync("auth/refresh", new { RefreshToken = _refreshToken });
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();

            if (result?.Data is null || !result.Data.Success)
            {
                Logout();
                return false;
            }

            _token = result.Data.Token;
            _refreshToken = result.Data.RefreshToken;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Logout()
    {
        _token = null;
        _refreshToken = null;
        CurrentUser = null;
        AuthStateChanged?.Invoke(this, null);
    }
}
