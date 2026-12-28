using System.Diagnostics;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Devices;

/// <summary>
/// Tells the server this computer is alive while a user is signed in: at sign-in, at the server's interval,
/// soon after a printer or device change, and once on sign-out / closing. Everything runs in the background,
/// sends one at a time (so a late "alive" never lands after "signed_out"), and fails silently.
/// </summary>
public sealed class DeviceHeartbeatService : IDisposable
{
    private readonly IReportingSession _session;
    private readonly IHeartbeatSender _sender;
    private readonly IHeartbeatPayloadSource _payloads;
    private readonly IHardwareSource _hardware;
    private readonly IHeartbeatClock _clock;

    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly object _gate = new();
    private CancellationTokenSource? _loop;
    private CancellationTokenSource? _inFlight;
    private Task _finalSignal = Task.CompletedTask;
    private bool _started;

    public DeviceHeartbeatService(IReportingSession session, IHeartbeatSender sender,
        IHeartbeatPayloadSource payloads, IHardwareSource hardware, IHeartbeatClock clock)
    {
        _session = session;
        _sender = sender;
        _payloads = payloads;
        _hardware = hardware;
        _clock = clock;
    }

    /// <summary>Follows the session from now on. Call before a saved session is restored.</summary>
    public void Start()
    {
        if (_started) return;
        _started = true;
        _session.AuthStateChanged += OnAuthStateChanged;
        _session.SigningOut += OnSigningOut;
        if (_session.IsAuthenticated) BeginReporting();
    }

    /// <summary>
    /// App is closing. Sends "closing" when a user is signed in; the task also covers a sign-out signal that
    /// is still on its way. Never takes longer than <see cref="DeviceMonitorConstants.FinalSignalTimeout"/>.
    /// </summary>
    public Task CloseAsync()
    {
        SendFinal(DeviceMonitorConstants.Events.Closing);
        lock (_gate) return _finalSignal;
    }

    public void Dispose()
    {
        _session.AuthStateChanged -= OnAuthStateChanged;
        _session.SigningOut -= OnSigningOut;
        StopReporting();
    }

    private void OnAuthStateChanged(object? sender, UserInfo? user)
    {
        if (user != null) BeginReporting();
        else StopReporting();
    }

    private void OnSigningOut(object? sender, EventArgs e) => SendFinal(DeviceMonitorConstants.Events.SignedOut);

    private void BeginReporting()
    {
        CancellationTokenSource loop;
        lock (_gate)
        {
            _loop?.Cancel();
            _loop = loop = new CancellationTokenSource();
        }
        var ct = loop.Token;
        _ = Task.Run(() => ReportAsync(ct));
    }

    /// <returns>True when reporting was running.</returns>
    private bool StopReporting()
    {
        lock (_gate)
        {
            if (_loop == null) return false;
            _loop.Cancel();
            _loop = null;
            return true;
        }
    }

    // The token is read now, on the caller's thread, because it is dropped right after.
    private void SendFinal(string eventName)
    {
        var token = _session.Token;
        if (!StopReporting() || string.IsNullOrEmpty(token)) return;
        var signal = Task.Run(() => SendFinalAsync(eventName, token));
        lock (_gate) _finalSignal = signal;
    }

    private async Task SendFinalAsync(string eventName, string token)
    {
        try
        {
            using var limit = new CancellationTokenSource(DeviceMonitorConstants.FinalSignalTimeout);
            // A heartbeat in flight is let through first; one that takes too long is abandoned.
            if (!await _sendGate.WaitAsync(DeviceMonitorConstants.InFlightGrace, limit.Token).ConfigureAwait(false))
            {
                lock (_gate) _inFlight?.Cancel();
                await _sendGate.WaitAsync(limit.Token).ConfigureAwait(false);
            }
            try
            {
                await _sender.SendAsync(_payloads.BuildSignal(eventName), token, limit.Token)
                    .WaitAsync(limit.Token).ConfigureAwait(false);
            }
            finally { _sendGate.Release(); }
        }
        catch (Exception ex) { Trace.TraceInformation($"Monitor {eventName} signal not sent: {ex.Message}"); }
    }

    private async Task ReportAsync(CancellationToken ct)
    {
        HardwareSnapshot? changed = null;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var snapshot = changed ?? await _hardware.CaptureAsync().WaitAsync(ct).ConfigureAwait(false);
                var next = await SendAliveAsync(snapshot, ct).ConfigureAwait(false);
                changed = await WaitAsync(next, Signature(snapshot), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                Trace.TraceWarning($"Monitor reporting: {ex.Message}");
                changed = null;
                try { await _clock.Delay(DeviceMonitorConstants.DefaultInterval, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }
    }

    private async Task<TimeSpan> SendAliveAsync(HardwareSnapshot snapshot, CancellationToken ct)
    {
        await _sendGate.WaitAsync(ct).ConfigureAwait(false);
        // Not linked to the loop: signing out waits for this send instead of cutting it off half way.
        using var limit = new CancellationTokenSource(DeviceMonitorConstants.SendTimeout);
        try
        {
            lock (_gate) _inFlight = limit;
            ct.ThrowIfCancellationRequested();
            var token = _session.Token;
            if (string.IsNullOrEmpty(token)) return DeviceMonitorConstants.DefaultInterval;

            var request = _payloads.BuildAlive(snapshot);
            var reply = await _sender.SendAsync(request, token, limit.Token).WaitAsync(limit.Token).ConfigureAwait(false);

            if (reply.Unauthorized && !ct.IsCancellationRequested
                && await _session.TryRefreshQuietlyAsync(token).WaitAsync(limit.Token).ConfigureAwait(false)
                && !ct.IsCancellationRequested
                && _session.Token is { Length: > 0 } renewed)
            {
                reply = await _sender.SendAsync(request, renewed, limit.Token).WaitAsync(limit.Token).ConfigureAwait(false);
            }
            return NextInterval(reply.NextInMs);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Trace.TraceInformation($"Monitor heartbeat not sent: {ex.Message}");
            return DeviceMonitorConstants.DefaultInterval;
        }
        finally
        {
            lock (_gate) _inFlight = null;
            _sendGate.Release();
        }
    }

    /// <summary>Sleeps until the next heartbeat is due, or returns early with the new hardware state.</summary>
    private async Task<HardwareSnapshot?> WaitAsync(TimeSpan interval, string sent, CancellationToken ct)
    {
        var left = interval;
        while (left > TimeSpan.Zero)
        {
            var step = left < DeviceMonitorConstants.ChangeCheckInterval ? left : DeviceMonitorConstants.ChangeCheckInterval;
            await _clock.Delay(step, ct).ConfigureAwait(false);
            left -= step;
            if (left <= TimeSpan.Zero) break;

            var now = await _hardware.CaptureAsync().WaitAsync(ct).ConfigureAwait(false);
            if (Signature(now) != sent) return now;
        }
        return null;
    }

    /// <summary>The server's interval, kept between 30 seconds and 10 minutes.</summary>
    public static TimeSpan NextInterval(int? nextInMs)
    {
        if (nextInMs is not { } ms) return DeviceMonitorConstants.DefaultInterval;
        var asked = TimeSpan.FromMilliseconds(ms);
        if (asked < DeviceMonitorConstants.MinInterval) return DeviceMonitorConstants.MinInterval;
        return asked > DeviceMonitorConstants.MaxInterval ? DeviceMonitorConstants.MaxInterval : asked;
    }

    /// <summary>What counts as a change. Printing and ready are the same, or every bill would send a heartbeat.</summary>
    public static string Signature(HardwareSnapshot snapshot)
    {
        var printers = snapshot.Printers?.Select(p => string.Join('|', p.Name, p.Port,
            p.State == DeviceMonitorConstants.PrinterStates.Printing ? DeviceMonitorConstants.PrinterStates.Ready : p.State,
            p.IsDefault, string.Join(',', p.Uses)));
        var devices = snapshot.Peripherals?.Select(d => string.Join('|', d.Key, d.Name, d.Kind));
        return $"{(printers == null ? "?" : string.Join(';', printers))}#{(devices == null ? "?" : string.Join(';', devices))}";
    }
}
