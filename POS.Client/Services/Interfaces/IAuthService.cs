using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<bool> RefreshTokenAsync(string? failedToken = null);
    Task<bool> TryRestoreSessionAsync();
    void Logout();
    bool IsAuthenticated { get; }
    string? Token { get; }
    UserInfo? CurrentUser { get; }
    event EventHandler<UserInfo?> AuthStateChanged;
    event EventHandler SessionExpired;
}
