using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Models.Devices;
using POS.Client.Services.Devices;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.Tests.Views;
using POS.Client.ViewModels.Devices;
using POS.Client.Views.Devices;
using Xunit;

namespace POS.Client.Tests.Devices;

internal static class MonitorData
{
    public static DeviceInfo Device(string id, string status = "active", string store = "Sangamner") => new()
    {
        Id = id,
        MachineName = $"PC-{id}",
        Label = $"Counter {id}",
        Status = status,
        StatusText = status,
        StoreName = store,
        LocalIp = $"192.168.1.{id}",
        PublicIp = "103.1.2.3",
        LatencyMs = 40,
        Outdated = status != "active",
        LastSeenAt = DateTime.UtcNow.AddMinutes(-5),
        User = new DeviceUser { Name = "Asha", Username = "asha", Role = "store_admin" },
        Os = new OsInfo { Name = "Windows 11 Pro", Arch = "x64" },
        AppVersion = "3.0.20",
        Printers = new() { new PrinterReport { Name = "TVS RP3160", Connection = "usb", State = "offline", StateText = "Offline", Uses = new[] { "Bills" } } },
        Peripherals = new() { new PeripheralInfo { Key = "VID_0C2E&PID_0B61", Name = "Voyager", Kind = "scanner", Connected = true } },
        Problems = new() { "Bill printer is offline" },
    };

    public static DeviceList List(params DeviceInfo[] devices) => new()
    {
        Summary = new DeviceSummary { Installed = devices.Length, Active = devices.Count(d => d.Status == "active") },
        Devices = devices.ToList(),
    };
}

internal sealed class FakeMonitor : IDeviceMonitorService, IClipboardService
{
    public DeviceList List = new();
    public Task<DeviceList> ListAsync() => Task.FromResult(List);
    public Task<DeviceDetail> GetAsync(string id) => Task.FromResult(new DeviceDetail
    {
        Events = new() { new DeviceEvent { At = DateTime.UtcNow, Type = "signed_in", Text = "Asha signed in" } },
    });
    public Task RenameAsync(string id, string label) => Task.CompletedTask;
    public Task RemoveAsync(string id) => Task.CompletedTask;
    public bool TrySetText(string text) => true;
}

public class DeviceMonitorViewModelTests
{
    private static (DeviceMonitorViewModel Vm, FakeMonitor Service) Loaded(params DeviceInfo[] devices)
    {
        var service = new FakeMonitor { List = MonitorData.List(devices) };
        var vm = new DeviceMonitorViewModel(service, service);
        vm.RefreshCommand.Execute(null);
        return (vm, service);
    }

    [Fact]
    public void Tiles_filter_and_a_second_click_clears()
    {
        var (vm, _) = Loaded(MonitorData.Device("1"), MonitorData.Device("2", "offline", "Nashik"));
        var inactive = vm.Tiles.Single(t => t.Kind == MonitorTileKind.Inactive);

        vm.SelectTileCommand.Execute(inactive);
        Assert.Equal("2", Assert.Single(vm.Rows).Id);
        vm.SelectTileCommand.Execute(inactive);
        Assert.Equal(2, vm.Rows.Count);
    }

    [Fact]
    public void Store_status_and_search_filter()
    {
        var (vm, _) = Loaded(MonitorData.Device("1"), MonitorData.Device("2", "closed", "Nashik"));

        vm.SelectedStore = "Nashik";
        Assert.Equal("2", Assert.Single(vm.Rows).Id);
        vm.SelectedStore = "All Stores";
        vm.SearchText = "192.168.1.1";
        Assert.Equal("1", Assert.Single(vm.Rows).Id);
        vm.SearchText = "tvs";
        Assert.Equal(2, vm.Rows.Count);
        vm.SelectedStatus = vm.StatusOptions.Single(o => o.Value == "closed");
        Assert.Equal("2", Assert.Single(vm.Rows).Id);
    }

    [Fact]
    public void Refresh_keeps_selection_rows_and_a_rename_in_progress()
    {
        var (vm, service) = Loaded(MonitorData.Device("1"), MonitorData.Device("2"));
        var row = vm.Rows[1];
        vm.GridSelection = row;
        vm.StartRenameCommand.Execute(null);
        vm.RenameText = "Billing";

        service.List = MonitorData.List(MonitorData.Device("2", "closed"), MonitorData.Device("1"));
        vm.RefreshCommand.Execute(null);

        Assert.Same(row, vm.SelectedRow);
        Assert.Same(row, vm.Rows[0]);
        Assert.Equal("Closed", row.StatusLabel);
        Assert.True(vm.IsRenaming);
        Assert.Equal("Billing", vm.RenameText);
        Assert.Single(vm.Events);
    }

    [Fact]
    public void Health_is_green_without_problems_and_an_active_computer_cannot_be_removed()
    {
        var (vm, _) = Loaded(MonitorData.Device("1") with { Problems = new() });

        Assert.Contains("All computers OK", vm.HealthText);
        Assert.False(vm.Rows[0].CanRemove);
        Assert.Equal("In use now. Sign out on it first.", vm.Rows[0].RemoveTip);
    }

    [Fact]
    public void Monitor_is_for_the_super_admin_only()
    {
        Assert.True(SuperAdminScreens.IsBlocked(DeviceMonitorConstants.NavKey, new FakePermissions(false)));
        Assert.False(SuperAdminScreens.IsBlocked(DeviceMonitorConstants.NavKey, new FakePermissions(true)));
    }
}

/// <summary>The Monitor screen with its detail panel, built and laid out off screen at 1366x768.</summary>
public class DeviceMonitorViewLoadTests
{
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    [Fact]
    public void Screen_and_detail_panel_fit_1366_wide()
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var service = new FakeMonitor { List = MonitorData.List(MonitorData.Device("1"), MonitorData.Device("2", "offline")) };
            var vm = new DeviceMonitorViewModel(service, service);
            var view = new DeviceMonitorView(vm);
            vm.RefreshCommand.Execute(null);
            vm.GridSelection = vm.Rows[1];

            view.Measure(new Size(1366, 660));
            view.Arrange(new Rect(0, 0, 1366, 660));
            view.UpdateLayout();

            var grid = (DataGrid)view.FindName("DevicesGrid");
            Assert.Equal(2, grid.Items.Count);
            Assert.True(grid.Columns.Sum(c => c.ActualWidth) <= grid.ActualWidth + 1,
                $"columns {grid.Columns.Sum(c => c.ActualWidth)} > grid {grid.ActualWidth}");
            var texts = Descendants<TextBlock>(view).Select(t => t.Text).ToList();
            Assert.Contains("Counter 2", texts);
            Assert.Contains("Asha signed in", texts);
            Assert.Contains(texts, t => t.StartsWith("Last known state, as of"));
            Assert.False(view.IsAutoRefreshing); // not on screen
        });
    }
}
