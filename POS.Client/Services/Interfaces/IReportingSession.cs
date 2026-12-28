using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>What background reporting needs from the signed-in session, without ever disturbing it.</summary>
public interface IReportingSession
{
    bool IsAuthenticated { get; }
    string? Token { get; }
    event EventHandler<UserInfo?> AuthStateChanged;
    /// <summary>Raised while <see cref="Token"/> is still set, just before the session is dropped.</summary>
    event EventHandler? SigningOut;
    /// <summary>Renews an expired token. A refusal changes nothing: no logout, no "session expired".</summary>
    Task<bool> TryRefreshQuietlyAsync(string failedToken);
}
