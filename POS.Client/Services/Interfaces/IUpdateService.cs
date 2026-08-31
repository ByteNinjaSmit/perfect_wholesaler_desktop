using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Wraps the Velopack update client. Every member is safe to call on a
/// non-installed build (dev run / portable copy): checks report
/// <see cref="UpdateCheckResult.UpdatesUnsupported"/> and apply is rejected,
/// rather than throwing.
/// </summary>
public interface IUpdateService
{
    /// <summary>Version string of the running build (e.g. "2.4.0").</summary>
    string CurrentVersion { get; }

    /// <summary>True when this build can actually download and apply updates.</summary>
    bool CanApplyUpdates { get; }

    /// <summary>True when configuration asks for a check shortly after startup.</summary>
    bool CheckOnStartup { get; }

    /// <summary>Configured release feed URL (for display on the About screen).</summary>
    string FeedUrl { get; }

    /// <summary>Queries the release feed. Never throws — failures surface via the result.</summary>
    Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default);

    /// <summary>
    /// Downloads the update reported by the most recent successful
    /// <see cref="CheckForUpdatesAsync"/> (re-checking if that cache is empty),
    /// then relaunches into it. Does not return on success — the process is replaced.
    /// </summary>
    Task DownloadAndApplyAsync(IProgress<int>? progress = null, CancellationToken ct = default);
}
