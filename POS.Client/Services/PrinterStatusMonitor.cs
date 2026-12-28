using System.Printing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;
using POS.Client.Helpers;

namespace POS.Client.Services;

/// <summary>Live state of the printer bills go to.</summary>
public enum PrinterState
{
    Ready,
    Printing,
    PdfMode,
    Offline,
    Disconnected,
    PaperOut,
    Attention,
    NotFound,
}

/// <summary>
/// Polls the bill printer (Settings ▸ Printer Settings choice, else the Windows default) and exposes
/// a live status for the billing screens' printer badge. Bind with
/// <c>{Binding Source={x:Static svc:PrinterStatusMonitor.Instance}, Path=Text}</c> / <c>Path=Brush</c>.
/// USB printers are checked at the device level too, so a pulled cable shows "Disconnected"
/// even while the Windows spooler still reports the queue as idle.
/// </summary>
public sealed partial class PrinterStatusMonitor : ObservableObject
{
    // Lazy: created on first use, after every static field below is initialised.
    private static readonly Lazy<PrinterStatusMonitor> LazyInstance = new(() => new PrinterStatusMonitor());
    public static PrinterStatusMonitor Instance => LazyInstance.Value;

    /// <summary>
    /// Gate for silent counter-bill printing: false only when a finished probe says the printer
    /// is definitely not usable (disconnected / offline / missing / paper out). Before the first
    /// probe, or if the monitor itself fails, printing proceeds.
    /// </summary>
    public static bool AllowsSilentPrint()
    {
        try
        {
            var m = Instance;
            return !m._probed || m.State is not (PrinterState.Disconnected or PrinterState.Offline
                                                 or PrinterState.NotFound or PrinterState.PaperOut);
        }
        catch { return true; }
    }

    /// <summary>
    /// Live (synchronous) check of a named printer: false when it is disconnected / offline / missing / out of paper.
    /// Used to route report prints; never throws (unknown = usable, so a probe failure cannot block printing).
    /// </summary>
    public static bool IsUsable(string printerName)
    {
        try
        {
            using var server = new LocalPrintServer();
            using var queue = new PrintQueue(server, printerName);
            var (state, _, _) = ProbeQueue(queue);
            return state is not (PrinterState.Disconnected or PrinterState.Offline or PrinterState.NotFound or PrinterState.PaperOut);
        }
        catch (PrintQueueException) { return false; }
        catch { return true; }
    }

    private volatile bool _probed;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);
    private const string UsbPortPrefix = "USB";
    // GUID_DEVINTERFACE_USBPRINT — usbprint.sys publishes one interface per connected USB printer.
    private const string UsbPrintInterfaceKey =
        @"SYSTEM\CurrentControlSet\Control\DeviceClasses\{28d78fad-5a12-11d1-ae5b-0000f803a8c2}";

    private static readonly SolidColorBrush OkBrush   = Frozen(0x0B, 0x6B, 0x1E);
    private static readonly SolidColorBrush InfoBrush = Frozen(0x15, 0x65, 0xC0);
    private static readonly SolidColorBrush WarnBrush = Frozen(0xE6, 0x51, 0x00);
    private static readonly SolidColorBrush BadBrush  = Frozen(0xC6, 0x28, 0x28);

    [ObservableProperty] private PrinterState _state = PrinterState.Ready;
    [ObservableProperty] private string _text = "Checking…";
    [ObservableProperty] private Brush _brush = InfoBrush;
    [ObservableProperty] private string _detail = string.Empty;

    /// <summary>True when a bill sent now would come out of a real printer.</summary>
    public bool IsReady => State is PrinterState.Ready or PrinterState.Printing;

    private readonly DispatcherTimer _timer;
    private int _polling;

    private PrinterStatusMonitor()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background, Application.Current.Dispatcher)
        {
            Interval = PollInterval,
        };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    /// <summary>Re-check now (e.g. after the printer choice changes in Settings).</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref _polling, 1) == 1) return; // previous poll still running
        Task.Run(Probe).ContinueWith(t =>
        {
            Interlocked.Exchange(ref _polling, 0);
            var (state, label, detail) = t.IsCompletedSuccessfully
                ? t.Result
                : (PrinterState.Attention, "Unknown", t.Exception?.GetBaseException().Message ?? string.Empty);
            Application.Current?.Dispatcher.BeginInvoke(() => Apply(state, label, detail));
        });
    }

    private void Apply(PrinterState state, string label, string detail)
    {
        State  = state;
        Text   = label;
        Detail = detail;
        Brush  = state switch
        {
            PrinterState.Ready or PrinterState.Printing => OkBrush,
            PrinterState.PdfMode => InfoBrush,
            PrinterState.PaperOut or PrinterState.Attention => WarnBrush,
            _ => BadBrush,
        };
        OnPropertyChanged(nameof(IsReady));
        _probed = true;
    }

    // ── Probe (background thread) ─────────────────────────────────────────────

    private static (PrinterState State, string Label, string Detail) Probe()
    {
        if (PrintOutputSettings.AlwaysSavePdf)
            return (PrinterState.PdfMode, "Save as PDF", "Settings ▸ Printer Settings: always save as PDF");

        using var server = new LocalPrintServer();
        var queue = ResolveTargetQueue(server);
        if (queue == null)
        {
            return PrintOutput.HasPhysicalPrinter()
                ? (PrinterState.NotFound, "Printer not found", PrintOutputSettings.PrinterName)
                : (PrinterState.PdfMode, "No printer - PDF", "No printer installed; bills are saved as PDF");
        }

        using (queue)
            return ProbeQueue(queue);
    }

    /// <summary>State of one installed queue (badge above, and the Monitor's printer list). Blocking spooler calls.</summary>
    internal static (PrinterState State, string Label, string Detail) ProbeQueue(PrintQueue queue)
    {
        if (PrintOutput.IsVirtualPrinter(queue.Name))
            return (PrinterState.PdfMode, "PDF printer", queue.Name);

        if (IsUsbPort(queue.QueuePort?.Name) && !IsUsbPortConnected(queue.QueuePort!.Name))
            return (PrinterState.Disconnected, "Disconnected", $"{queue.Name}: USB cable / power off");

        queue.Refresh();
        if (queue.IsOffline || queue.IsNotAvailable)
            return (PrinterState.Offline, "Offline", queue.Name);
        if (queue.IsOutOfPaper)
            return (PrinterState.PaperOut, "Paper out", queue.Name);
        if (queue.IsPaperJammed)
            return (PrinterState.Attention, "Paper jam", queue.Name);
        if (queue.IsDoorOpened)
            return (PrinterState.Attention, "Cover open", queue.Name);
        if (queue.IsInError || queue.HasPaperProblem || queue.NeedUserIntervention || queue.IsOutOfMemory)
            return (PrinterState.Attention, "Needs attention", queue.Name);
        if (queue.IsPrinting || queue.IsProcessing || queue.NumberOfJobs > 0)
            return (PrinterState.Printing, "Printing…", $"{queue.Name}: {queue.NumberOfJobs} job(s)");
        return (PrinterState.Ready, "Ready", queue.Name);
    }

    /// <summary>The configured bill printer, else the Windows default; null when it no longer exists.</summary>
    private static PrintQueue? ResolveTargetQueue(LocalPrintServer server)
    {
        var wanted = PrintOutputSettings.PrinterName;
        try
        {
            // Opened by name (throws when missing) — no full enumeration every poll, no leaked handles.
            return !string.IsNullOrWhiteSpace(wanted)
                ? new PrintQueue(server, wanted)
                : LocalPrintServer.GetDefaultPrintQueue();
        }
        catch { return null; }
    }

    private static bool IsUsbPort(string? port)
        => !string.IsNullOrEmpty(port) && port.StartsWith(UsbPortPrefix, StringComparison.OrdinalIgnoreCase)
           && int.TryParse(port.AsSpan(UsbPortPrefix.Length), out _);

    /// <summary>
    /// Maps a spooler port (USB001) to its USB device via the usbprint interface "Port Number"
    /// and asks Plug and Play whether that device is present right now.
    /// Unknown mapping → assume connected (never show a false "Disconnected").
    /// </summary>
    private static bool IsUsbPortConnected(string port)
    {
        if (!int.TryParse(port.AsSpan(UsbPortPrefix.Length), out var portNumber)) return true;
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(UsbPrintInterfaceKey);
            if (root == null) return true;
            bool mapped = false;
            foreach (var name in root.GetSubKeyNames())
            {
                using var parameters = root.OpenSubKey($@"{name}\#\Device Parameters");
                if (parameters?.GetValue("Port Number") is not int n || n != portNumber) continue;
                mapped = true;
                var instanceId = InterfaceKeyToInstanceId(name);
                if (instanceId != null && IsDevicePresent(instanceId)) return true;
            }
            return !mapped;
        }
        catch { return true; }
    }

    /// <summary>"##?#USB#VID_x&amp;PID_y#SERIAL#{guid}" → "USB\VID_x&amp;PID_y\SERIAL".</summary>
    private static string? InterfaceKeyToInstanceId(string key)
    {
        var parts = key.TrimStart('#', '?').Split('#');
        return parts.Length >= 3 ? $@"{parts[0]}\{parts[1]}\{parts[2]}" : null;
    }

    private const int CR_SUCCESS = 0;
    private const int CM_LOCATE_DEVNODE_NORMAL = 0; // fails for devices that are not present

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, int flags);

    private static bool IsDevicePresent(string instanceId)
        => CM_Locate_DevNodeW(out _, instanceId, CM_LOCATE_DEVNODE_NORMAL) == CR_SUCCESS;

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
