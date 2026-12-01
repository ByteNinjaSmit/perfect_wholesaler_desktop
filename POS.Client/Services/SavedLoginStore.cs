using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace POS.Client.Services;

/// <summary>
/// Local "Remember me" store: saved login list (username + password) encrypted with Windows DPAPI
/// (current OS user only). File: %AppData%\PerfectWholesaler\saved_logins.dat.
/// Independent of session.dat so logout never wipes saved logins.
/// </summary>
internal static class SavedLoginStore
{
    private const int MaxSavedLogins = 10;

    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PerfectWholesaler", "saved_logins.dat");

    private static readonly object _lock = new();

    internal sealed record SavedLogin(string Username, string Password, DateTime LastUsedUtc);

    private sealed record StoreData(List<SavedLogin> Logins);

    /// <summary>Saved logins, most recently used first.</summary>
    internal static IReadOnlyList<SavedLogin> LoadAll()
    {
        lock (_lock)
            return Read().Logins.OrderByDescending(l => l.LastUsedUtc).ToList();
    }

    internal static SavedLogin? Find(string username)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;
        return LoadAll().FirstOrDefault(l => Same(l.Username, username));
    }

    /// <summary>Insert or update the entry for this username (moves to top).</summary>
    internal static void Save(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return;
        username = username.Trim();

        lock (_lock)
        {
            var data = Read();
            data.Logins.RemoveAll(l => Same(l.Username, username));
            data.Logins.Add(new SavedLogin(username, password, DateTime.UtcNow));

            var trimmed = data.Logins.OrderByDescending(l => l.LastUsedUtc).Take(MaxSavedLogins).ToList();
            Write(new StoreData(trimmed));
        }
    }

    internal static void Remove(string username)
    {
        lock (_lock)
        {
            var data = Read();
            if (data.Logins.RemoveAll(l => Same(l.Username, username)) > 0)
                Write(data);
        }
    }

    private static bool Same(string a, string b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static StoreData Read()
    {
        if (!File.Exists(_path)) return new StoreData(new List<SavedLogin>());
        try
        {
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(_path), null, DataProtectionScope.CurrentUser);
            var data = JsonSerializer.Deserialize<StoreData>(Encoding.UTF8.GetString(plain));
            var logins = data?.Logins ?? new List<SavedLogin>();
            var store = new StoreData(logins.Where(l => !string.IsNullOrWhiteSpace(l?.Username)).ToList());
            // Entries saved before username sign-in (email only) are unusable —
            // rewrite so their passwords do not linger on disk.
            if (store.Logins.Count != logins.Count) Write(store);
            return store;
        }
        catch
        {
            // Corrupt or belongs to another Windows user — start clean.
            try { File.Delete(_path); } catch { }
            return new StoreData(new List<SavedLogin>());
        }
    }

    private static void Write(StoreData data)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var json = JsonSerializer.Serialize(data);
            var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_path, cipher);
        }
        catch
        {
            // Convenience feature — never block login on disk failure.
        }
    }
}
