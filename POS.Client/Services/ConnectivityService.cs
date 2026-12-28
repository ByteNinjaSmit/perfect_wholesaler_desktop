using System.Diagnostics;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Polls network + backend reachability on a timer and publishes a
/// <see cref="ConnectivityStatus"/>. The app requires the server (and thus a
/// working connection), so the navbar surfaces this so staff notice outages.
/// </summary>
public class ConnectivityService : IConnectivityService
{
    private readonly HttpClient _http;
    private readonly string _healthUrl;
    private readonly string _serverHost;
    private DispatcherTimer? _timer;
    private bool _probing;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(4);

    // Latency thresholds (ms) for quality buckets.
    private const long ExcellentMaxMs = 250;
    private const long GoodMaxMs      = 900;

    public ConnectivityStatus Current { get; private set; } = ConnectivityStatus.Unknown;
    public event EventHandler<ConnectivityStatus>? StatusChanged;

    public ConnectivityService(IHttpClientFactory factory, IConfiguration config)
    {
        // Dedicated short-timeout client so a dead server fails fast, not after 30s.
        _http = factory.CreateClient("POSAuth");

        var baseUrl = config["ApiSettings:BaseUrl"] ?? "http://localhost:5000/api/v1";
        // Health endpoint lives at the host root (/health), not under /api/v1.
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            _healthUrl  = $"{uri.Scheme}://{uri.Authority}/health";
            _serverHost = uri.Host;
        }
        else
        {
            _healthUrl  = "http://localhost:5000/health";
            _serverHost = "localhost";
        }
    }

    public void Start()
    {
        if (_timer != null) return;
        _timer = new DispatcherTimer { Interval = PollInterval };
        _timer.Tick += async (_, _) => await CheckNowAsync();
        _timer.Start();
        _ = CheckNowAsync();
    }

    public async Task CheckNowAsync()
    {
        if (_probing) return;
        _probing = true;
        try
        {
            var networkUp = NetworkInterface.GetIsNetworkAvailable();
            var localIp = GetLocalIPv4();

            // Real internet test — independent of the (possibly local) app server,
            // so loopback can't make us look "online" when wifi is off.
            var (internetUp, pingMs) = networkUp ? await ProbeInternetAsync() : (false, 0L);

            bool serverUp = false;
            long serverMs = 0;
            if (networkUp)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    using var resp = await _http.GetAsync(_healthUrl, cts.Token);
                    sw.Stop();
                    serverUp = resp.IsSuccessStatusCode;
                    serverMs = sw.ElapsedMilliseconds;
                }
                catch { serverUp = false; }
            }

            // App needs the internet — treat no-internet as offline even if the
            // local server still answers over loopback.
            var online = networkUp && internetUp;
            // Latency shown = server round-trip when reachable, else the internet ping.
            var latency = serverUp ? serverMs : pingMs;

            var quality = !online    ? ConnectionQuality.Offline
                        : !serverUp  ? ConnectionQuality.NoServer
                        : serverMs <= ExcellentMaxMs ? ConnectionQuality.Excellent
                        : serverMs <= GoodMaxMs      ? ConnectionQuality.Good
                        : ConnectionQuality.Poor;

            Publish(new ConnectivityStatus(online, serverUp, latency, localIp, _serverHost, quality));
        }
        finally { _probing = false; }
    }

    // Confirms real internet: ICMP ping to a public DNS, with an HTTP 204
    // fallback for networks that block ICMP. Returns (reachable, latencyMs).
    private async Task<(bool ok, long ms)> ProbeInternetAsync()
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync("1.1.1.1", 1500);
            if (reply.Status == IPStatus.Success)
                return (true, reply.RoundtripTime);
        }
        catch { /* ICMP may be blocked — try HTTP next */ }

        try
        {
            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var resp = await _http.GetAsync(
                "http://clients3.google.com/generate_204", cts.Token);
            sw.Stop();
            if ((int)resp.StatusCode == 204 || resp.IsSuccessStatusCode)
                return (true, sw.ElapsedMilliseconds);
        }
        catch { /* no internet */ }

        return (false, 0);
    }

    private void Publish(ConnectivityStatus status)
    {
        Current = status;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            StatusChanged?.Invoke(this, status);
        else
            dispatcher.BeginInvoke(() => StatusChanged?.Invoke(this, status));
    }

    // First non-loopback IPv4 bound to an operational adapter (the LAN address).
    internal static string GetLocalIPv4()
    {
        try
        {
            // The adapter with a gateway is the real network; virtual ones (VPN, Hyper-V) come after it.
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces()
                         .Where(n => n.OperationalStatus == OperationalStatus.Up)
                         .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count > 0))
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                foreach (var ip in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily == AddressFamily.InterNetwork
                        && !System.Net.IPAddress.IsLoopback(ip.Address))
                        return ip.Address.ToString();
                }
            }
        }
        catch { /* ignore — fall through */ }
        return "—";
    }
}
