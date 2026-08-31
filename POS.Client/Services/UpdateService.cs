using Microsoft.Extensions.Configuration;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using Velopack;

namespace POS.Client.Services;

/// <inheritdoc />
public sealed class UpdateService : IUpdateService
{
    private readonly UpdateManager _manager;

    // Cached between a successful check and the apply the user then confirms, so
    // the modal does not have to hit the feed twice.
    private UpdateInfo? _pending;

    public UpdateService(IConfiguration config)
    {
        FeedUrl = Trimmed(config[UpdateConstants.FeedUrlKey], UpdateConstants.DefaultFeedUrl);
        var channel = Trimmed(config[UpdateConstants.ChannelKey], UpdateConstants.DefaultChannel);

        CheckOnStartup = bool.TryParse(config[UpdateConstants.CheckOnStartupKey], out var check)
            ? check
            : UpdateConstants.DefaultCheckOnStartup;

        _manager = new UpdateManager(FeedUrl, new UpdateOptions { ExplicitChannel = channel });
    }

    public string FeedUrl { get; }

    public bool CheckOnStartup { get; }

    public string CurrentVersion =>
        _manager.CurrentVersion?.ToString()
        ?? typeof(UpdateService).Assembly.GetName().Version?.ToString(3)
        ?? "0.0.0";

    public bool CanApplyUpdates => _manager.IsInstalled;

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        var current = CurrentVersion;

        if (!_manager.IsInstalled)
            return UpdateCheckResult.Unsupported(current);

        try
        {
            _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return UpdateCheckResult.Failed(current, ex.Message);
        }

        if (_pending is null)
            return UpdateCheckResult.UpToDate(current);

        var asset = _pending.TargetFullRelease;
        return UpdateCheckResult.Available(
            current,
            asset.Version.ToString(),
            string.IsNullOrWhiteSpace(asset.NotesMarkdown) ? null : asset.NotesMarkdown.Trim());
    }

    public async Task DownloadAndApplyAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        if (!_manager.IsInstalled)
            throw new InvalidOperationException("This build cannot apply updates.");

        var update = _pending
            ?? await _manager.CheckForUpdatesAsync().ConfigureAwait(false)
            ?? throw new InvalidOperationException("No update is available to install.");

        await _manager
            .DownloadUpdatesAsync(update, p => progress?.Report(p), cancelToken: ct)
            .ConfigureAwait(false);

        // Replaces the current process with the new version — does not return.
        _manager.ApplyUpdatesAndRestart(update);
    }

    private static string Trimmed(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}
