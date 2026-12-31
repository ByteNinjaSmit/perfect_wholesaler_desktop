using System.Windows.Input;

namespace POS.Client.ViewModels.Reports;

public enum TileTone { Plain, Good, Bad }

/// <summary>One figure tile above a report list; a tile with a command also filters the list.</summary>
public sealed record StatTile(string Caption, string Value)
{
    public TileTone Tone { get; init; }
    public string Note { get; init; } = string.Empty;
    public ICommand? Command { get; init; }
    public object? Parameter { get; init; }
    public bool IsActive { get; init; }
    public bool IsClickable => Command != null;
}
