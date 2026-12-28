using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>Printers and devices at one moment; a null list means it could not be read yet.</summary>
public sealed record HardwareSnapshot(
    IReadOnlyList<PrinterReport>? Printers,
    IReadOnlyList<PeripheralReport>? Peripherals);

public interface IHardwareSource
{
    /// <summary>Probes off the calling thread; never hangs and never throws.</summary>
    Task<HardwareSnapshot> CaptureAsync();
}

public interface IHeartbeatPayloadSource
{
    /// <summary>The full "alive" report.</summary>
    HeartbeatRequest BuildAlive(HardwareSnapshot hardware);
    /// <summary>The quick signed_out / closing report: no probing.</summary>
    HeartbeatRequest BuildSignal(string eventName);
}

public readonly record struct HeartbeatResponse(bool Unauthorized, int? NextInMs);

public interface IHeartbeatSender
{
    Task<HeartbeatResponse> SendAsync(HeartbeatRequest request, string token, CancellationToken ct);
}

public interface IHeartbeatClock
{
    Task Delay(TimeSpan duration, CancellationToken ct);
}

public sealed class HeartbeatClock : IHeartbeatClock
{
    public Task Delay(TimeSpan duration, CancellationToken ct) => Task.Delay(duration, ct);
}
