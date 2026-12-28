using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Devices;
using POS.Client.Services.Devices;
using Xunit;

namespace POS.Client.Tests.Devices;

public class PeripheralClassifierTests
{
    private const string Hub = @"USB\ROOT_HUB30\4&1";

    [Fact]
    public void One_entry_per_physical_device_with_product_name_and_kind()
    {
        var records = new[]
        {
            new PnpRecord(Hub, null, "USB", "USBHUB3"),
            new PnpRecord(@"USB\VID_0C2E&PID_0B61\A", Hub, "USB", "usbccgp", "Voyager 1250g", Description: "USB Composite Device"),
            new PnpRecord(@"USB\VID_0C2E&PID_0B61&MI_00\B", @"USB\VID_0C2E&PID_0B61\A", "HIDClass", Description: "USB Input Device"),
            new PnpRecord(@"HID\VID_0C2E&PID_0B61&MI_00\C", @"USB\VID_0C2E&PID_0B61&MI_00\B", "Keyboard", Description: "HID Keyboard Device"),
            new PnpRecord(@"USB\VID_046D&PID_C077\D", Hub, "HIDClass", Description: "USB Input Device", BusName: "USB Optical Mouse"),
            new PnpRecord(@"HID\VID_046D&PID_C077\E", @"USB\VID_046D&PID_C077\D", "Mouse", Description: "HID-compliant mouse"),
            new PnpRecord(@"USB\VID_1A86&PID_7523\F", Hub, "Ports", FriendlyName: "USB-SERIAL CH340 (COM3)", BusName: "USB2.0-Serial"),
        };

        var found = PeripheralClassifier.Classify(records);

        Assert.Equal(new[] { "scanner", "serial", "mouse" }, found.Select(f => f.Kind));
        Assert.Equal(new[] { "Voyager 1250g", "USB-SERIAL CH340 (COM3)", "USB Optical Mouse" }, found.Select(f => f.Name));
        Assert.Equal("VID_0C2E&PID_0B61", found[0].Key);
    }
}

public class PrinterReportRulesTests
{
    [Theory]
    [InlineData("TVS", "USB001", false, "usb")]
    [InlineData("HP", "192.168.1.20", false, "network")]
    [InlineData(@"\\server\HP", "HP", false, "network")]
    [InlineData("Microsoft Print to PDF", "PORTPROMPT:", true, "virtual")]
    public void Connection_comes_from_the_port(string name, string port, bool isVirtual, string expected) =>
        Assert.Equal(expected, PrinterReportRules.Connection(name, port, isVirtual));

    [Fact]
    public void A_chosen_printer_that_is_gone_is_listed_as_not_found()
    {
        var targets = PrinterReportRules.Targets(new PrintDefaults("Old Thermal", "", false, true),
            new Dictionary<string, DocPrintProfile>(), new[] { "HP" }, "HP", _ => string.Empty);

        var printers = PrinterReportRules.Arrange(new[] { new PrinterReport { Name = "HP", State = "ready" } }, targets);

        var gone = Assert.Single(printers, p => p.State == DeviceMonitorConstants.PrinterStates.NotFound);
        Assert.Equal("Old Thermal", gone.Name);
        Assert.Equal(new[] { "Bills" }, gone.Uses);
        Assert.Equal(new[] { "A4" }, printers.Single(p => p.Name == "HP").Uses);
    }
}
