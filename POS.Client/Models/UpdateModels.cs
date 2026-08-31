namespace POS.Client.Models;

/// <summary>Outcome of a single update-feed check. Immutable; built via the factory members.</summary>
public sealed record UpdateCheckResult
{
    /// <summary>A newer release is available and this build can apply it.</summary>
    public required bool UpdateAvailable { get; init; }

    /// <summary>Version of the running build (e.g. "2.4.0").</summary>
    public required string CurrentVersion { get; init; }

    /// <summary>Version offered by the feed. Null unless <see cref="UpdateAvailable"/>.</summary>
    public string? NewVersion { get; init; }

    /// <summary>Release notes (markdown/plain) for <see cref="NewVersion"/>, when the feed supplies them.</summary>
    public string? ReleaseNotes { get; init; }

    /// <summary>
    /// The running build is not a Velopack install (dev run / portable copy), so
    /// updates cannot be downloaded or applied.
    /// </summary>
    public bool UpdatesUnsupported { get; init; }

    /// <summary>Set when the check itself failed (offline, feed unreachable, bad manifest).</summary>
    public string? Error { get; init; }

    public static UpdateCheckResult Unsupported(string current) =>
        new() { UpdateAvailable = false, CurrentVersion = current, UpdatesUnsupported = true };

    public static UpdateCheckResult Failed(string current, string error) =>
        new() { UpdateAvailable = false, CurrentVersion = current, Error = error };

    public static UpdateCheckResult UpToDate(string current) =>
        new() { UpdateAvailable = false, CurrentVersion = current };

    public static UpdateCheckResult Available(string current, string next, string? notes) =>
        new() { UpdateAvailable = true, CurrentVersion = current, NewVersion = next, ReleaseNotes = notes };
}
