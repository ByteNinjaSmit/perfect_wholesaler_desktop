using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary><see cref="ISessionStore"/> over the DPAPI-protected session file.</summary>
public sealed class CredentialSessionStore : ISessionStore
{
    public (string? AccessToken, string? RefreshToken, string Username) Load() => CredentialStore.Load();
    public void Save(string accessToken, string refreshToken, string username) =>
        CredentialStore.Save(accessToken, refreshToken, username);
    public void Clear() => CredentialStore.Clear();
}
