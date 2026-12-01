using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace POS.Client.Services;

/// <summary>
/// Persists session tokens to disk using Windows DPAPI (encrypted to current OS user).
/// File lives in %AppData%\PerfectWholesaler\session.dat — unreadable by other Windows accounts.
/// </summary>
internal static class CredentialStore
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PerfectWholesaler", "session.dat");

    private record SessionData(string AccessToken, string RefreshToken, string Username);

    internal static void Save(string accessToken, string refreshToken, string username)
    {
        var dir = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(new SessionData(accessToken, refreshToken, username));
        var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_path, cipher);
    }

    internal static (string? AccessToken, string? RefreshToken, string Username) Load()
    {
        if (!File.Exists(_path)) return (null, null, "");
        try
        {
            var cipher = File.ReadAllBytes(_path);
            var plain = ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser);
            var data = JsonSerializer.Deserialize<SessionData>(Encoding.UTF8.GetString(plain));
            if (string.IsNullOrWhiteSpace(data?.Username))
            {
                // Session saved before username sign-in (email only) — sign in again.
                Clear();
                return (null, null, "");
            }
            return (data.AccessToken, data.RefreshToken, data.Username);
        }
        catch
        {
            Clear();
            return (null, null, "");
        }
    }

    internal static void Clear()
    {
        try { if (File.Exists(_path)) File.Delete(_path); } catch { }
    }
}
