using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.ViewModels.Reports;

/// <summary>One chip of a "pick one" row (segment, source).</summary>
public sealed partial class ChoiceChip : ObservableObject
{
    public ChoiceChip(string value, string label)
    {
        Value = value;
        _label = label;
    }

    public string Value { get; }
    [ObservableProperty] private string _label;
    [ObservableProperty] private bool _isActive;
}
