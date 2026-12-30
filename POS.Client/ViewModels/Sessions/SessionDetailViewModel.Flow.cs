using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.ViewModels.Sessions;

public enum FlowDirection { All, In, Out }

// The money flow tab: group chips, filters and the table rows.
public partial class SessionDetailViewModel
{
    private IReadOnlyList<FlowLine> _lines = Array.Empty<FlowLine>();
    private FlowTotals _totals = new();

    [ObservableProperty] private IReadOnlyList<FlowGroupChip> _groups = Array.Empty<FlowGroupChip>();
    [ObservableProperty] private IReadOnlyList<FlowRow> _rows = Array.Empty<FlowRow>();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanExport))] private bool _showLines;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasFlowNotice))] private string _flowNotice = string.Empty;
    [ObservableProperty] private string _footerText = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsTruncated))] private string _truncatedText = string.Empty;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAll), nameof(ShowIn), nameof(ShowOut))]
    private FlowDirection _direction = FlowDirection.All;

    public bool HasFlowNotice => FlowNotice.Length > 0;
    public bool IsTruncated => TruncatedText.Length > 0;

    public bool ShowAll { get => Direction == FlowDirection.All; set => Filter(FlowDirection.All, value); }
    public bool ShowIn { get => Direction == FlowDirection.In; set => Filter(FlowDirection.In, value); }
    public bool ShowOut { get => Direction == FlowDirection.Out; set => Filter(FlowDirection.Out, value); }

    private void Filter(FlowDirection direction, bool chosen)
    {
        if (chosen) Direction = direction;
    }

    private FlowGroupChip? SelectedGroup => Groups.FirstOrDefault(g => g.IsSelected);

    partial void OnSearchTextChanged(string value) => BuildRows();
    partial void OnDirectionChanged(FlowDirection value) => BuildRows();

    /// <summary>A click filters the lines to the group; a second click shows all of them again.</summary>
    [RelayCommand]
    private void SelectGroup(FlowGroupChip? chip)
    {
        if (chip == null) return;
        var select = !chip.IsSelected;
        foreach (var other in Groups) other.IsSelected = false;
        chip.IsSelected = select;
        BuildRows();
    }

    private void ShowFlow(CashSessionFlow flow)
    {
        _lines = flow.Lines;
        _totals = flow.Totals;
        Groups = flow.Groups.Select(g => new FlowGroupChip(g)).ToList();
        ShowLines = flow.LinesAvailable;
        FlowNotice = flow.LinesAvailable ? string.Empty : NoLinesMessage;
        TruncatedText = flow.Truncated
            ? $"Only the first {flow.Lines.Count:N0} entries are listed. The totals above count every entry."
            : string.Empty;
        BuildRows();
    }

    private void ShowNoFlow(string notice)
    {
        _lines = Array.Empty<FlowLine>();
        _totals = new FlowTotals();
        Groups = Array.Empty<FlowGroupChip>();
        ShowLines = false;
        FlowNotice = notice;
        TruncatedText = string.Empty;
        BuildRows();
    }

    private void BuildRows()
    {
        if (!ShowLines)
        {
            Rows = Array.Empty<FlowRow>();
            FooterText = string.Empty;
            return;
        }

        var shown = _lines.Where(Matches).ToList();
        var rows = new List<FlowRow>(shown.Count + 2)
        {
            new()
            {
                Kind = FlowRowKind.Opening, Type = FlowRow.OpeningType, At = _session.OpenedAt,
                Balance = _totals.Opening,
            },
        };
        rows.AddRange(shown.Select(FlowRow.Of));
        rows.Add(new FlowRow
        {
            Kind = FlowRowKind.Expected,
            Type = _session.IsOpen ? SessionFigures.ExpectedNowLabel : SessionFigures.ExpectedLabel,
            At = _session.IsOpen ? null : _session.ClosedAt,
            Balance = _totals.Expected,
        });
        Rows = rows;

        var filtered = Direction != FlowDirection.All || SearchText.Trim().Length > 0 || SelectedGroup != null;
        FooterText = filtered
            ? $"Showing {shown.Count:N0} of {Entries(_lines.Count)}  ·  Money in {SessionMoney.Full(shown.Sum(l => l.Received))}" +
              $"  ·  Money out {SessionMoney.Full(shown.Sum(l => l.Paid))}"
            : Entries(_lines.Count);
    }

    private static string Entries(int count) => count == 1 ? "1 entry" : $"{count:N0} entries";

    private bool Matches(FlowLine line)
    {
        if (Direction == FlowDirection.In && line.Received == 0) return false;
        if (Direction == FlowDirection.Out && line.Paid == 0) return false;
        if (SelectedGroup is { } group && !group.Holds(line)) return false;

        var text = SearchText.Trim();
        if (text.Length == 0) return true;
        var row = FlowRow.Of(line);
        return new[] { row.TypeText, row.RefNo, row.Party, row.Note, row.By }
            .Any(value => value.Contains(text, StringComparison.OrdinalIgnoreCase));
    }
}
