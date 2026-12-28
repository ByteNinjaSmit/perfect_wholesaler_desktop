using POS.Client.Constants;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>Printers and USB devices, each read off the UI thread with its own time limit.</summary>
public sealed class HardwareProbe : IHardwareSource
{
    private readonly TimeLimitedProbe<IReadOnlyList<PrinterReport>> _printers;
    private readonly TimeLimitedProbe<IReadOnlyList<PeripheralReport>> _peripherals;

    public HardwareProbe(PrinterInventory printers, PeripheralScanner peripherals)
    {
        _printers = new(printers.Read, DeviceMonitorConstants.ProbeTimeLimit);
        _peripherals = new(peripherals.Scan, DeviceMonitorConstants.ProbeTimeLimit);
    }

    public async Task<HardwareSnapshot> CaptureAsync()
    {
        var printers = _printers.ReadAsync();
        var peripherals = _peripherals.ReadAsync();
        return new HardwareSnapshot(await printers.ConfigureAwait(false), await peripherals.ConfigureAwait(false));
    }
}
