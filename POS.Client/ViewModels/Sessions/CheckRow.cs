using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.Sessions;

/// <summary>One money check: a green tick, or an amber warning with the bills behind it.</summary>
public sealed class CheckRow
{
    private readonly FlowCheck _check;

    public CheckRow(FlowCheck check)
    {
        _check = check;
        Items = check.Items.Select(item => new CheckItemRow(item)).ToList();
    }

    public bool IsWarning => _check.IsWarning;
    public string Icon => IsWarning ? "⚠" : "✓";
    public string Title => _check.Title;
    public string Detail => _check.Detail ?? string.Empty;
    public bool HasDetail => Detail.Length > 0;
    public bool HasAmount => IsWarning && _check.Amount is { } amount && amount != 0;
    public string AmountText => SessionMoney.Full(_check.Amount);
    public IReadOnlyList<CheckItemRow> Items { get; }
    public bool HasItems => Items.Count > 0;
}

public sealed class CheckItemRow
{
    private readonly FlowCheckItem _item;

    public CheckItemRow(FlowCheckItem item) => _item = item;

    public string RefNo => string.IsNullOrWhiteSpace(_item.RefNo) ? SessionMoney.Blank : _item.RefNo;
    public string Party => _item.Party ?? string.Empty;
    public string AmountText => SessionMoney.Full(_item.Amount);
    public string AtText => _item.At?.ToString("dd-MMM hh:mm tt") ?? string.Empty;
}
