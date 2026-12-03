using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.Interfaces;
using POS.Client.Services.LocalStore;

namespace POS.Client.Services.Preferences;

/// <summary>
/// <see cref="IFirmSelectionStore"/> over <c>%AppData%\PerfectWholesaler\firm-selection.json</c>:
/// <c>{ "{userScopeKey}|{screen}": { "optionKey": "store:&lt;id&gt;", "savedAtUtc": … } }</c>.
/// A different user / role / API host gets a different key, so nothing leaks across users.
/// </summary>
public sealed class FirmSelectionStore : IFirmSelectionStore
{
    private readonly IUserScopeKeyProvider _scopeKey;
    private readonly LocalJsonFileStore _file;
    private readonly Func<DateTime> _utcNow;

    public FirmSelectionStore(IUserScopeKeyProvider scopeKey)
        : this(scopeKey, new LocalJsonFileStore(LocalStorePaths.FirmSelectionFile), () => DateTime.UtcNow)
    {
    }

    public FirmSelectionStore(IUserScopeKeyProvider scopeKey, LocalJsonFileStore file, Func<DateTime> utcNow)
    {
        _scopeKey = scopeKey;
        _file     = file;
        _utcNow   = utcNow;
    }

    public sealed class Entry
    {
        [JsonPropertyName("optionKey")]  public string OptionKey { get; set; } = string.Empty;
        [JsonPropertyName("savedAtUtc")] public DateTime SavedAtUtc { get; set; }
    }

    public string? GetLast(string screen)
    {
        try
        {
            var key = KeyFor(screen);
            if (key == null) return null;
            var map = _file.Read<Dictionary<string, Entry>>();
            return map.TryGetValue(key, out var e) && !string.IsNullOrWhiteSpace(e?.OptionKey) ? e.OptionKey : null;
        }
        catch { return null; }
    }

    public void Remember(string screen, string optionKey)
    {
        try
        {
            var key = KeyFor(screen);
            if (key == null || string.IsNullOrWhiteSpace(optionKey)) return;
            var entry = new Entry { OptionKey = optionKey.Trim(), SavedAtUtc = _utcNow() };
            _file.Update<Dictionary<string, Entry>>(map => map[key] = entry);
        }
        catch { /* best-effort */ }
    }

    private string? KeyFor(string screen)
    {
        var scope = _scopeKey.Current;
        if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(screen)) return null;
        return $"{scope}|{screen.Trim().ToLowerInvariant()}";
    }
}
