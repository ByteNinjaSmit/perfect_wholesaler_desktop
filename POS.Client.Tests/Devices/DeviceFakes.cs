using System.Net;
using System.Net.Http;
using System.Text;
using POS.Client.Models;
using POS.Client.Models.Devices;
using POS.Client.Services.Devices;
using POS.Client.Services.Interfaces;

namespace POS.Client.Tests.Devices;

internal sealed class FakeSession : IReportingSession
{
    public string? Token { get; private set; }
    public bool IsAuthenticated => Token != null;
    public event EventHandler<UserInfo?>? AuthStateChanged;
    public event EventHandler? SigningOut;
    public Task<bool> TryRefreshQuietlyAsync(string failedToken) => Task.FromResult(false);

    public void SignIn(string token)
    {
        Token = token;
        AuthStateChanged?.Invoke(this, new UserInfo { Username = token });
    }

    public void SignOut()
    {
        SigningOut?.Invoke(this, EventArgs.Empty);
        Token = null;
        AuthStateChanged?.Invoke(this, null);
    }
}

internal sealed class FakeSender : IHeartbeatSender
{
    private readonly object _gate = new();
    private readonly List<(string Event, string Token)> _sent = new();
    public IReadOnlyList<(string Event, string Token)> Sent { get { lock (_gate) return _sent.ToList(); } }
    /// <summary>Runs before a report counts as delivered.</summary>
    public Func<HeartbeatRequest, CancellationToken, Task>? Before { get; set; }
    public int? NextInMs { get; set; } = 60_000;

    public async Task<HeartbeatResponse> SendAsync(HeartbeatRequest request, string token, CancellationToken ct)
    {
        if (Before != null) await Before(request, ct);
        lock (_gate) _sent.Add((request.Event, token));
        return new HeartbeatResponse(false, NextInMs);
    }
}

internal sealed class FakePayloads : IHeartbeatPayloadSource
{
    public HeartbeatRequest BuildAlive(HardwareSnapshot hardware) => new() { DeviceId = "d", Event = "alive" };
    public HeartbeatRequest BuildSignal(string eventName) => new() { DeviceId = "d", Event = eventName };
}

internal sealed class FakeHardware : IHardwareSource
{
    public volatile HardwareSnapshot Snapshot = new(Array.Empty<PrinterReport>(), Array.Empty<PeripheralReport>());
    public Task<HardwareSnapshot> CaptureAsync() => Task.FromResult(Snapshot);
}

/// <summary>Time passes only when the test says so.</summary>
internal sealed class FakeClock : IHeartbeatClock
{
    private readonly object _gate = new();
    private TaskCompletionSource? _waiting;
    public TimeSpan Elapsed { get; private set; }
    private TimeSpan _pending;

    public bool IsWaiting { get { lock (_gate) return _waiting is { Task.IsCompleted: false }; } }

    public Task Delay(TimeSpan duration, CancellationToken ct)
    {
        lock (_gate)
        {
            _pending = duration;
            _waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var source = _waiting;
            ct.Register(() => source.TrySetCanceled(ct));
            return source.Task;
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            Elapsed += _pending;
            _waiting!.TrySetResult();
        }
    }
}

internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, (HttpStatusCode, string)> _reply;
    public StubHandler(Func<HttpRequestMessage, (HttpStatusCode, string)> reply) => _reply = reply;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var (status, body) = _reply(request);
        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
    }
}

internal sealed class StubFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;
    public StubFactory(HttpMessageHandler handler) => _handler = handler;
    public HttpClient CreateClient(string name) =>
        new(_handler, disposeHandler: false) { BaseAddress = new Uri("http://test.local/") };
}

internal sealed class MemorySessionStore : ISessionStore
{
    public (string? Access, string? Refresh, string Username) Value = (null, null, string.Empty);
    public (string? AccessToken, string? RefreshToken, string Username) Load() => Value;
    public void Save(string accessToken, string refreshToken, string username) => Value = (accessToken, refreshToken, username);
    public void Clear() => Value = (null, null, string.Empty);
}
