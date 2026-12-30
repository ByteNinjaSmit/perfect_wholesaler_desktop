using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.Sessions;

/// <summary>"Cash sales (12) + ₹ 5,400.00": one group of movements; clicking it filters the lines.</summary>
public sealed partial class FlowGroupChip : ObservableObject
{
    private readonly FlowGroup _group;

    public FlowGroupChip(FlowGroup group) => _group = group;

    [ObservableProperty] private bool _isSelected;

    public string Key => _group.Key;
    public string Label => _group.Label;
    public bool IsMoneyIn => _group.Direction == CashEnums.DirectionIn;
    public string Caption => $"{_group.Label} ({_group.Count})";
    public string AmountText => $"{(IsMoneyIn ? "+" : "−")} {SessionMoney.Full(_group.Amount)}";
    public string Color => IsMoneyIn ? SessionFigures.Green : SessionFigures.Red;

    /// <summary>The server names every line after its group, so the type label says where it is counted.</summary>
    public bool Holds(FlowLine line) => string.Equals(line.TypeLabel, Label, StringComparison.OrdinalIgnoreCase);
}
