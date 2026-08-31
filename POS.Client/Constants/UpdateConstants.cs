namespace POS.Client.Constants;

/// <summary>
/// Auto-update configuration keys and fallbacks. Running values come from the
/// <c>UpdateSettings</c> section of <c>appsettings*.json</c>; the constants here
/// are used only when a key is absent (e.g. a dev build with no override).
/// </summary>
public static class UpdateConstants
{
    public const string FeedUrlKey        = "UpdateSettings:FeedUrl";
    public const string ChannelKey        = "UpdateSettings:Channel";
    public const string CheckOnStartupKey = "UpdateSettings:CheckOnStartup";

    /// <summary>
    /// Velopack release feed — a plain HTTP directory holding the artifacts that
    /// <c>vpk pack</c> produces (<c>releases.{channel}.json</c> + the <c>*.nupkg</c>
    /// payloads). Served as static files behind the billing edge; the POS already
    /// reaches this host and has a firewall rule for it.
    /// </summary>
    public const string DefaultFeedUrl = "https://billing.perfectwholesaler.in/updates";

    /// <summary>Release channel this build follows.</summary>
    public const string DefaultChannel = "stable";

    /// <summary>Whether to probe the feed once, shortly after the main window opens.</summary>
    public const bool DefaultCheckOnStartup = false;

    /// <summary>Grace delay after the window is shown before the silent startup check fires.</summary>
    public static readonly TimeSpan StartupCheckDelay = TimeSpan.FromSeconds(6);
}
