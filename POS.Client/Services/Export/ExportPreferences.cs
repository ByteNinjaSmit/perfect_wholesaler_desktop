using System.IO;
using System.Text.Json;
using POS.Client.Constants;

namespace POS.Client.Services.Export;

/// <summary>
/// Remembers the last folder an export was saved to, in %AppData%\PerfectWholesaler\export-prefs.json
/// (same best-effort pattern as <c>DepositAccountPreferenceStore</c>: never blocks an export).
/// </summary>
public static class ExportPreferences
{
    private const string FileName = "export-prefs.json";

    private sealed class Prefs { public string? LastFolder { get; set; } }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PerfectWholesaler", FileName);

    /// <summary>Last used folder when it still exists, otherwise the default exports folder (created).</summary>
    public static string ResolveFolder()
    {
        var folder = GetLastFolder();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) folder = ExportLimits.DefaultFolder;
        try { Directory.CreateDirectory(folder); } catch { /* the dialog falls back to Documents */ }
        return folder;
    }

    public static string? GetLastFolder()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath))?.LastFolder
                : null;
        }
        catch { return null; }
    }

    public static void SetLastFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Prefs { LastFolder = folder }));
        }
        catch { /* preference persistence is best-effort */ }
    }
}
