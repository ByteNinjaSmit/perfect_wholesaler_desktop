using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using POS.Client.Constants;

namespace POS.Client.Services.LocalStore;

/// <summary>
/// Best-effort JSON file under <c>%AppData%\PerfectWholesaler</c> for per-device
/// preferences and caches. One process-wide lock per path; writes are atomic
/// (temp file, then replace). Never throws: a missing / corrupt / unreadable file
/// reads as <c>new T()</c> and a failed write is a no-op — a preference must never
/// block billing.
/// </summary>
public sealed class LocalJsonFileStore
{
    private static readonly ConcurrentDictionary<string, object> Locks = new(StringComparer.OrdinalIgnoreCase);
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly string _path;
    private readonly object _lock;

    /// <param name="fileName">File name, e.g. <see cref="LocalStorePaths.FirmSelectionFile"/>.</param>
    /// <param name="directory">Folder override (tests); defaults to <see cref="LocalStorePaths.AppDataFolder"/>.</param>
    public LocalJsonFileStore(string fileName, string? directory = null)
    {
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("File name is required.", nameof(fileName));
        _path = Path.GetFullPath(Path.Combine(directory ?? LocalStorePaths.AppDataFolder, fileName));
        _lock = Locks.GetOrAdd(_path, _ => new object());
    }

    public string FilePath => _path;

    public T Read<T>() where T : new()
    {
        lock (_lock) return ReadUnlocked<T>();
    }

    public void Write<T>(T value)
    {
        lock (_lock) WriteUnlocked(value);
    }

    /// <summary>Read-modify-write under the file lock (no lost updates between callers).</summary>
    public void Update<T>(Action<T> mutate) where T : new()
    {
        ArgumentNullException.ThrowIfNull(mutate);
        lock (_lock)
        {
            var value = ReadUnlocked<T>();
            try { mutate(value); }
            catch { return; }
            WriteUnlocked(value);
        }
    }

    private T ReadUnlocked<T>() where T : new()
    {
        try
        {
            if (!File.Exists(_path)) return new T();
            var json = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(json)) return new T();
            return JsonSerializer.Deserialize<T>(json) ?? new T();
        }
        catch
        {
            return new T();
        }
    }

    private void WriteUnlocked<T>(T value)
    {
        var tmp = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, WriteOptions));
            if (File.Exists(_path)) File.Replace(tmp, _path, destinationBackupFileName: null);
            else File.Move(tmp, _path);
        }
        catch
        {
            // Best-effort persistence — never surface to the caller.
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
        }
    }
}
