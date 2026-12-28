namespace POS.Client.ViewModels.Devices;

// One line of the Monitor's detail panel. Records: an unchanged list is not rebuilt on refresh.

/// <summary>Status colours. Every coloured mark on the screen also carries text.</summary>
public static class MonitorColors
{
    public const string Green = "#2E7D32";
    public const string Amber = "#C25E00";
    public const string Red = "#C62828";
    public const string Grey = "#7B828C";
    public const string Blue = "#1565C0";
    public const string Navy = "#1C3A5C";
}

public sealed record InfoLine(string Label, string Value, bool CanCopy = false);
public sealed record ChipLine(string Label, string Text, string Color);
public sealed record PrinterLine(string Name, string State, string Color, string Detail, string Uses);
public sealed record PeripheralLine(string Icon, string Name, string Kind, string State, string Color);
public sealed record EventLine(string When, string Text);
