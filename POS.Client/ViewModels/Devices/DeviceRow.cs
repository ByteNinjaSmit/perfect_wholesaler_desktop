using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models.Devices;

namespace POS.Client.ViewModels.Devices;

/// <summary>One computer in the list and its detail panel. Updated in place so a refresh never flickers.</summary>
public sealed class DeviceRow : ObservableObject
{
    public DeviceRow(DeviceInfo info, DateTime utcNow) => Update(info, utcNow);

    public DeviceInfo Info { get; private set; } = new();
    private DateTime _now;

    public void Update(DeviceInfo info, DateTime utcNow)
    {
        Info = info;
        _now = utcNow;
        Chips = Keep(Chips, DeviceDetailBuilder.Chips(info));
        ComputerLines = Keep(ComputerLines, DeviceDetailBuilder.Computer(info));
        AccountLines = Keep(AccountLines, DeviceDetailBuilder.Account(info));
        NetworkLines = Keep(NetworkLines, DeviceDetailBuilder.Network(info));
        Printers = Keep(Printers, DeviceDetailBuilder.Printers(info));
        Peripherals = Keep(Peripherals, DeviceDetailBuilder.Peripherals(info));
        Problems = Keep(Problems, info.Problems);
        OnPropertyChanged(string.Empty);
    }

    // The same instance keeps the bound list (and its tooltips and scroll position) untouched.
    private static IReadOnlyList<T> Keep<T>(IReadOnlyList<T>? current, IReadOnlyList<T> next) =>
        current != null && current.SequenceEqual(next) ? current : next;

    public IReadOnlyList<ChipLine> Chips { get; private set; } = null!;
    public IReadOnlyList<InfoLine> ComputerLines { get; private set; } = null!;
    public IReadOnlyList<InfoLine> AccountLines { get; private set; } = null!;
    public IReadOnlyList<InfoLine> NetworkLines { get; private set; } = null!;
    public IReadOnlyList<PrinterLine> Printers { get; private set; } = null!;
    public IReadOnlyList<PeripheralLine> Peripherals { get; private set; } = null!;
    public IReadOnlyList<string> Problems { get; private set; } = null!;

    public string Id => Info.Id;
    public bool IsActive => DeviceDetailBuilder.IsActive(Info);
    private bool Named => !string.IsNullOrWhiteSpace(Info.Label);
    public string Name => Named ? Info.Label! : Info.MachineName ?? "Unknown";
    public string SubName => Named ? Info.MachineName ?? string.Empty : "Not named";

    public string StatusLabel => Info.Status switch
    {
        DeviceMonitorConstants.Statuses.Active => "Active",
        DeviceMonitorConstants.Statuses.SignedOut => "Signed out",
        DeviceMonitorConstants.Statuses.Closed => "Closed",
        _ => "Offline",
    };
    public string StatusColor => Info.Status switch
    {
        DeviceMonitorConstants.Statuses.Active => MonitorColors.Green,
        DeviceMonitorConstants.Statuses.Offline => MonitorColors.Red,
        _ => MonitorColors.Grey,
    };
    public string StatusText => Info.StatusText ?? StatusLabel;

    public string StoreName => Info.StoreName ?? "—";
    public string UserName => Info.User?.Name ?? "—";
    public string UserRole => Info.User?.Role?.Replace('_', ' ') ?? string.Empty;
    public string LocalIp => Info.LocalIp ?? "—";
    public string PublicIp => Info.PublicIp ?? string.Empty;
    /// <summary>"11 Pro" under the Windows heading.</summary>
    public string OsName => Info.Os?.Name?.Replace("Windows ", string.Empty) ?? "—";
    public string AppVersion => Info.AppVersion ?? "—";
    public bool IsOutdated => Info.Outdated;

    private PrinterReport? Bill => DeviceDetailBuilder.BillPrinter(Info);
    public string PrinterName => Bill?.Name ?? "No printer";
    public string PrinterState => Bill == null ? "None" : Bill.StateText ?? Bill.State;
    public string PrinterColor => !IsActive || Bill == null ? MonitorColors.Grey : DeviceDetailBuilder.PrinterColor(Bill.State);
    public bool HasPrinterTrouble => DeviceDetailBuilder.HasPrinterTrouble(Info);

    public int ProblemCount => Info.Problems.Count;
    public bool HasProblems => Info.Problems.Count > 0;
    public bool HasNoProblems => !HasProblems;
    public string ProblemsText => string.Join(Environment.NewLine, Info.Problems);
    public int DeviceCount => Info.Peripherals.Count(p => p.Connected);

    public string LastSeenAgo => IsActive ? "now" : DeviceDetailBuilder.Ago(Info.LastSeenAt, _now);
    public string LastSeenExact => DeviceDetailBuilder.When(Info.LastSeenAt);

    public bool IsStale => !IsActive;
    public string StaleText => $"Last known state, as of {LastSeenExact}";

    public bool CanRemove => !IsActive;
    public string RemoveTip => IsActive ? "In use now. Sign out on it first." : "Remove from this list";

    public bool Matches(string search) =>
        search.Length == 0 || new[] { Info.MachineName, Info.Label, Info.User?.Name, Info.User?.Username, Info.LocalIp, Info.PublicIp }
            .Concat(Info.Printers.Select(p => p.Name))
            .Any(v => v != null && v.Contains(search, StringComparison.OrdinalIgnoreCase));
}
