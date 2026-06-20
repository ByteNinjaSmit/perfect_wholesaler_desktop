namespace POS.Client.Models;

/// <summary>Connection quality buckets derived from server reachability + latency.</summary>
public enum ConnectionQuality
{
    Offline,    // no network adapter / no internet
    NoServer,   // network up but backend unreachable
    Poor,       // server up but slow
    Good,       // server up, acceptable latency
    Excellent,  // server up, low latency
}

/// <summary>Snapshot of the desktop app's network + backend connectivity.</summary>
public sealed record ConnectivityStatus(
    bool NetworkUp,
    bool ServerUp,
    long LatencyMs,
    string LocalIp,
    string ServerHost,
    ConnectionQuality Quality)
{
    public static ConnectivityStatus Unknown =>
        new(false, false, 0, "—", "—", ConnectionQuality.Offline);
}
