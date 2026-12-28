using System.Diagnostics;
using System.Net;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.Devices;
using POS.Client.Services;
using POS.Client.Services.Devices;
using POS.Client.Services.Interfaces;
using Xunit;

namespace POS.Client.Tests.Devices;

public class DeviceIdentityTests
{
    private const string Guid = "4c4c4544-0042-3510-8051-b4c04f4a3232";

    [Fact]
    public void Id_is_stable_64_hex_and_hides_the_machine_guid()
    {
        var id = new DeviceIdentity(() => Guid, "BILLING-1").DeviceId;

        Assert.Equal(id, new DeviceIdentity(() => Guid, "BILLING-1").DeviceId);
        Assert.Matches("^[0-9a-f]{64}$", id);
        Assert.DoesNotContain(Guid.Replace("-", ""), id);
        Assert.NotEqual(id, new DeviceIdentity(() => Guid, "BILLING-2").DeviceId);
    }
}

public class HeartbeatPayloadTests
{
    private sealed class Info : ISystemInfoReader
    {
        public OsInfo ReadOs() => new() { Name = "Windows 11 Pro", Version = "10.0.26100", Arch = "x64" };
        public SystemDetails ReadSystem() => new() { RamTotalMb = 8000 };
    }

    private sealed class Net : IConnectivityService
    {
        public ConnectivityStatus Current { get; set; } = ConnectivityStatus.Unknown;
#pragma warning disable CS0067
        public event EventHandler<ConnectivityStatus>? StatusChanged;
#pragma warning restore CS0067
        public void Start() { }
        public Task CheckNowAsync() => Task.CompletedTask;
    }

    private sealed class Version : IUpdateService
    {
        public string CurrentVersion => "3.0.20";
        public bool CanApplyUpdates => false;
        public bool CheckOnStartup => false;
        public string FeedUrl => string.Empty;
        public Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task DownloadAndApplyAsync(IProgress<int>? progress = null, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private static HeartbeatPayloadBuilder Builder(string localIp = "—") =>
        new(new DeviceIdentity(() => "guid", "PC"), new Info(), new Net(), new Version(), () => localIp);

    [Fact]
    public void The_first_report_reads_the_address_itself() =>
        Assert.Equal("192.168.1.5", Builder("192.168.1.5").BuildAlive(new HardwareSnapshot(null, null)).LocalIp);

    private static string Json(HeartbeatRequest request) => JsonSerializer.Serialize(request, HeartbeatSender.JsonOptions);

    [Fact]
    public void Alive_is_cut_to_the_limits_and_has_no_json_null()
    {
        var printers = Enumerable.Range(0, 40)
            .Select(i => new PrinterReport { Name = new string('p', 200), Connection = "usb", State = "ready" }).ToList();
        var devices = Enumerable.Range(0, 50)
            .Select(i => new PeripheralReport { Key = $"K{i}", Name = new string('d', 200), Kind = "other" }).ToList();

        var request = Builder().BuildAlive(new HardwareSnapshot(printers, devices));

        Assert.Equal(DeviceMonitorConstants.MaxPrinters, request.Printers!.Count);
        Assert.Equal(DeviceMonitorConstants.MaxPeripherals, request.Peripherals!.Count);
        Assert.Equal(DeviceMonitorConstants.MaxTextLength, request.Printers[0].Name.Length);
        Assert.Equal(DeviceMonitorConstants.MaxTextLength, request.Peripherals[0].Name.Length);
        Assert.Null(request.LocalIp);      // "—" is not an address
        Assert.Null(request.LatencyMs);    // server not reachable
        Assert.DoesNotContain("null", Json(request));
    }

    [Fact]
    public void Unread_lists_are_left_out_and_empty_lists_are_sent()
    {
        Assert.DoesNotContain("printers", Json(Builder().BuildAlive(new HardwareSnapshot(null, null))));
        Assert.Contains("\"printers\":[]", Json(Builder().BuildAlive(
            new HardwareSnapshot(Array.Empty<PrinterReport>(), Array.Empty<PeripheralReport>()))));
    }

    [Fact]
    public void Sign_out_and_closing_carry_only_the_id_and_the_event()
    {
        var json = Json(Builder().BuildSignal(DeviceMonitorConstants.Events.SignedOut));

        using var document = JsonDocument.Parse(json);
        Assert.Equal(new[] { "deviceId", "event" }, document.RootElement.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void Started_at_is_the_same_for_the_whole_run()
    {
        var hardware = new HardwareSnapshot(null, null);
        Assert.Equal(Builder().BuildAlive(hardware).StartedAt, Builder().BuildAlive(hardware).StartedAt);
    }
}

public class DeviceHeartbeatServiceTests : IDisposable
{
    private readonly FakeSession _session = new();
    private readonly FakeSender _sender = new();
    private readonly FakeHardware _hardware = new();
    private readonly FakeClock _clock = new();
    private readonly DeviceHeartbeatService _service;

    public DeviceHeartbeatServiceTests()
    {
        _service = new DeviceHeartbeatService(_session, _sender, new FakePayloads(), _hardware, _clock);
        _service.Start();
    }

    public void Dispose() => _service.Dispose();

    private static void Until(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Timed out");
            Thread.Sleep(5);
        }
    }

    private void TickUntilSent(int count)
    {
        while (_sender.Sent.Count < count)
        {
            Until(() => _clock.IsWaiting || _sender.Sent.Count >= count);
            if (_sender.Sent.Count >= count) return;
            _clock.Tick();
        }
    }

    [Fact]
    public void Nothing_is_sent_before_sign_in_then_at_once_and_at_the_servers_interval()
    {
        Assert.Empty(_sender.Sent);
        _sender.NextInMs = 90_000;

        _session.SignIn("asha");
        Until(() => _sender.Sent.Count == 1 && _clock.IsWaiting);
        TickUntilSent(2);

        Assert.Equal(TimeSpan.FromSeconds(90), _clock.Elapsed);
        Assert.All(_sender.Sent, s => Assert.Equal(("alive", "asha"), s));
    }

    [Fact]
    public void A_printer_change_sends_within_seconds()
    {
        _session.SignIn("asha");
        Until(() => _sender.Sent.Count == 1 && _clock.IsWaiting);

        _hardware.Snapshot = new(new[] { new PrinterReport { Name = "TVS", State = "offline" } }, null);
        TickUntilSent(2);

        Assert.Equal(DeviceMonitorConstants.ChangeCheckInterval, _clock.Elapsed);
    }

    [Fact]
    public async Task Sign_out_is_sent_with_the_old_token_and_nothing_follows_until_the_next_sign_in()
    {
        _session.SignIn("asha");
        Until(() => _sender.Sent.Count == 1 && _clock.IsWaiting);

        _session.SignOut();
        await _service.CloseAsync(); // also waits for the sign-out signal

        Assert.Equal(new[] { ("alive", "asha"), ("signed_out", "asha") }, _sender.Sent);

        _session.SignIn("ravi");
        Until(() => _sender.Sent.Count == 3);
        Assert.Equal(("alive", "ravi"), _sender.Sent[2]);
    }

    [Fact]
    public async Task Closing_waits_for_the_heartbeat_in_flight_so_it_arrives_last()
    {
        var release = new TaskCompletionSource();
        var started = false;
        _sender.Before = (request, _) =>
        {
            if (request.Event != "alive") return Task.CompletedTask;
            started = true;
            return release.Task;
        };
        _session.SignIn("asha");
        Until(() => Volatile.Read(ref started));

        var closing = _service.CloseAsync();
        release.SetResult();
        await closing;

        Assert.Equal(new[] { "alive", "closing" }, _sender.Sent.Select(s => s.Event));
    }

    [Fact]
    public async Task A_hung_heartbeat_is_abandoned_and_closing_takes_at_most_two_seconds()
    {
        var started = false;
        _sender.Before = (request, ct) =>
        {
            if (request.Event != "alive") return Task.CompletedTask;
            started = true;
            return Task.Delay(Timeout.Infinite, ct);
        };
        _session.SignIn("asha");
        Until(() => Volatile.Read(ref started));

        var watch = Stopwatch.StartNew();
        await _service.CloseAsync();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), watch.Elapsed.ToString());
        Assert.Equal(new[] { "closing" }, _sender.Sent.Select(s => s.Event));
    }

    [Fact]
    public async Task Closing_without_a_signed_in_user_sends_nothing()
    {
        await _service.CloseAsync();
        Assert.Empty(_sender.Sent);
    }

    [Theory]
    [InlineData(null, 60)]
    [InlineData(1000, 30)]
    [InlineData(120_000, 120)]
    [InlineData(99_000_000, 600)]
    public void Server_interval_is_clamped(int? ms, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), DeviceHeartbeatService.NextInterval(ms));

    [Fact]
    public void A_stuck_probe_starts_no_second_thread_and_returns_the_last_list()
    {
        var calls = 0;
        using var stuck = new ManualResetEventSlim();
        var probe = new TimeLimitedProbe<string>(() =>
        {
            if (Interlocked.Increment(ref calls) > 1) stuck.Wait();
            return "list " + calls;
        }, TimeSpan.FromMilliseconds(100));

        Assert.Equal("list 1", probe.ReadAsync().Result);
        Assert.Equal("list 1", probe.ReadAsync().Result);
        Assert.Equal("list 1", probe.ReadAsync().Result);
        Assert.Equal(2, calls);
        stuck.Set();
    }
}

public class QuietRefreshTests
{
    [Fact]
    public async Task A_refused_quiet_refresh_leaves_the_session_alone()
    {
        var store = new MemorySessionStore();
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/auth/login" => (HttpStatusCode.OK, """{"success":true,"data":{"accessToken":"a1","refreshToken":"r1"}}"""),
            "/auth/refresh" => (HttpStatusCode.Unauthorized, "{}"),
            _ => (HttpStatusCode.NotFound, "{}"),
        });
        var auth = new AuthService(new StubFactory(handler), store);
        var expired = false;
        auth.SessionExpired += (_, _) => expired = true;
        var tokenAtSignOut = string.Empty;
        auth.SigningOut += (_, _) => tokenAtSignOut = auth.Token;
        await auth.LoginAsync(new LoginRequest { Username = "asha", Password = "x" });

        Assert.False(await auth.TryRefreshQuietlyAsync("a1"));
        Assert.True(auth.IsAuthenticated);
        Assert.False(expired);

        auth.Logout();
        Assert.Equal("a1", tokenAtSignOut);
        Assert.Null(auth.Token);
    }
}
