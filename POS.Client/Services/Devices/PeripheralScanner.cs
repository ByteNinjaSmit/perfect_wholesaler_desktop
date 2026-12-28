using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>The USB devices plugged in right now.</summary>
public sealed class PeripheralScanner
{
    public IReadOnlyList<PeripheralReport> Scan() =>
        PeripheralClassifier.Classify(PnpDeviceEnumerator.PresentUsbDevices());
}
