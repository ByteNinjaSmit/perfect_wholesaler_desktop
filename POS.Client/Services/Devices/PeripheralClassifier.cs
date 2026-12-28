using System.Text.RegularExpressions;
using POS.Client.Constants;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>
/// Turns device nodes into one entry per physical USB device (hubs excluded): a composite device and its
/// interface / HID / disk children count once, and the kind comes from their classes and names.
/// </summary>
public static class PeripheralClassifier
{
    private const string UsbDevicePrefix = @"USB\VID_";
    private const string InterfaceMarker = "&MI_";

    private static readonly string[] Enumerators = { @"USB\", @"HID\", @"USBSTOR\", @"USBPRINT\" };

    private static readonly Regex VendorProduct =
        new(@"VID_(?<vid>[0-9A-F]{4})&PID_[0-9A-F]{4}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ScannerName =
        new(@"scanner|\bscan\b|bar[\s-]?code|datalogic|newland|zebex|imager", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    /// <summary>Makers of barcode scanners whose products present themselves as plain keyboards.</summary>
    private static readonly HashSet<string> ScannerVendors =
        new(StringComparer.OrdinalIgnoreCase) { "0C2E", "05E0", "05F9", "1EAB" };
    /// <summary>Names Windows gives to any device of a kind; a product name says more.</summary>
    private static readonly Regex GenericName =
        new(@"^(usb composite device|usb input device|usb device|usb mass storage device|usb printing support|hid-compliant .*|hid keyboard device|usb attached scsi.*|unknown.*)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsUsbFamily(string instanceId) =>
        Enumerators.Any(e => instanceId.StartsWith(e, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<PeripheralReport> Classify(IEnumerable<PnpRecord> records)
    {
        var byId = records
            .Where(r => IsUsbFamily(r.InstanceId))
            .GroupBy(r => r.InstanceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var devices = byId.Values
            .Select(r => (Member: r, Owner: OwnerOf(r, byId)))
            .Where(x => x.Owner != null)
            .GroupBy(x => x.Owner!, x => x.Member)
            .Select(g => Describe(g.Key, g.OrderBy(m => m.InstanceId, StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(d => Rank(d.Kind))
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return NumberRepeatedKeys(devices);
    }

    private static PnpRecord? OwnerOf(PnpRecord record, IReadOnlyDictionary<string, PnpRecord> byId)
    {
        for (PnpRecord? node = record; node != null;
             node = node.ParentId != null ? byId.GetValueOrDefault(node.ParentId) : null)
        {
            if (IsHub(node)) return null;
            if (node.InstanceId.StartsWith(UsbDevicePrefix, StringComparison.OrdinalIgnoreCase)
                && !node.InstanceId.Contains(InterfaceMarker, StringComparison.OrdinalIgnoreCase))
                return node;
        }
        return null;
    }

    private static bool IsHub(PnpRecord r) =>
        r.InstanceId.StartsWith(@"USB\ROOT_HUB", StringComparison.OrdinalIgnoreCase)
        || (r.Service?.StartsWith("usbhub", StringComparison.OrdinalIgnoreCase) ?? false);

    private static PeripheralReport Describe(PnpRecord owner, IReadOnlyList<PnpRecord> members)
    {
        var match = VendorProduct.Match(owner.InstanceId);
        var kind = KindOf(match.Groups["vid"].Value, members);
        return new PeripheralReport
        {
            Key = match.Success ? match.Value.ToUpperInvariant() : owner.InstanceId.ToUpperInvariant(),
            Name = NameOf(owner, members, kind),
            Kind = kind,
        };
    }

    private static string KindOf(string vendor, IReadOnlyList<PnpRecord> members)
    {
        bool Has(params string[] classes) =>
            members.Any(m => classes.Contains(m.ClassName, StringComparer.OrdinalIgnoreCase));
        var names = string.Join(" | ", members.SelectMany(m => new[] { m.BusName, m.FriendlyName, m.Description }));
        bool Named(string word) => names.Contains(word, StringComparison.OrdinalIgnoreCase);

        if (ScannerName.IsMatch(names) || (ScannerVendors.Contains(vendor) && Has("Keyboard", "Ports", "HIDClass")))
            return DeviceMonitorConstants.Kinds.Scanner;
        if (Has("Camera", "Image")) return DeviceMonitorConstants.Kinds.Camera;
        if (Has("DiskDrive", "CDROM", "WPD")
            || members.Any(m => m.Service is { } s && (s.Equals("USBSTOR", StringComparison.OrdinalIgnoreCase)
                                                       || s.Equals("UASPStor", StringComparison.OrdinalIgnoreCase))))
            return DeviceMonitorConstants.Kinds.Storage;
        if (Has("Ports")) return DeviceMonitorConstants.Kinds.Serial;
        if (Has("Net")) return DeviceMonitorConstants.Kinds.Network;
        if (Has("Monitor", "Display")) return DeviceMonitorConstants.Kinds.Display;

        // A wireless receiver or gaming mouse shows both a keyboard and a mouse: the product name decides.
        if (Has("Keyboard", "Mouse"))
        {
            if (Named("keyboard") && Has("Keyboard") && !Named("mouse")) return DeviceMonitorConstants.Kinds.Keyboard;
            if (Named("mouse") && Has("Mouse") && !Named("keyboard")) return DeviceMonitorConstants.Kinds.Mouse;
            return Has("Keyboard") ? DeviceMonitorConstants.Kinds.Keyboard : DeviceMonitorConstants.Kinds.Mouse;
        }
        return Has("MEDIA", "AudioEndpoint") ? DeviceMonitorConstants.Kinds.Audio : DeviceMonitorConstants.Kinds.Other;
    }

    private static string NameOf(PnpRecord owner, IReadOnlyList<PnpRecord> members, string kind)
    {
        // A serial adapter's port entry carries the COM number staff need.
        if (kind == DeviceMonitorConstants.Kinds.Serial
            && members.FirstOrDefault(m => string.Equals(m.ClassName, "Ports", StringComparison.OrdinalIgnoreCase))?.FriendlyName is { } port)
            return port;

        var candidates = new[] { owner.BusName }
            .Concat(members.Select(m => m.BusName))
            .Concat(members.Select(m => m.FriendlyName))
            .Concat(new[] { owner.Description })
            .Concat(members.Select(m => m.Description));
        return candidates.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n) && !GenericName.IsMatch(n.Trim()))?.Trim()
               ?? Fallback(kind);
    }

    private static string Fallback(string kind) =>
        kind == DeviceMonitorConstants.Kinds.Other ? "USB device" : $"USB {kind}";

    private static int Rank(string kind)
    {
        for (var i = 0; i < DeviceMonitorConstants.Kinds.ByImportance.Count; i++)
            if (DeviceMonitorConstants.Kinds.ByImportance[i] == kind) return i;
        return int.MaxValue;
    }

    // Two identical devices share a vendor/product id; the server tells entries apart by key.
    private static IReadOnlyList<PeripheralReport> NumberRepeatedKeys(IReadOnlyList<PeripheralReport> devices)
    {
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return devices.Select(d =>
        {
            var count = seen[d.Key] = seen.GetValueOrDefault(d.Key) + 1;
            return count == 1 ? d : d with { Key = $"{d.Key}#{count}" };
        }).ToList();
    }
}
