using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.ViewModels.Devices;

public enum MonitorTileKind { Installed, Active, Inactive, PrinterProblems, Outdated }

/// <summary>One headline figure; clicking it filters the list, clicking again clears the filter.</summary>
public sealed partial class MonitorTile : ObservableObject
{
    public MonitorTile(MonitorTileKind kind, string label, string color)
    {
        Kind = kind;
        Label = label;
        Color = color;
    }

    public MonitorTileKind Kind { get; }
    public string Label { get; }
    public string Color { get; }
    [ObservableProperty] private int _count;
    [ObservableProperty] private bool _isSelected;

    public bool Accepts(DeviceRow row) => Kind switch
    {
        MonitorTileKind.Active => row.IsActive,
        MonitorTileKind.Inactive => !row.IsActive,
        MonitorTileKind.PrinterProblems => row.HasPrinterTrouble,
        MonitorTileKind.Outdated => row.IsOutdated,
        _ => true,
    };
}
