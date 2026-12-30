using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Sessions;

// Excel / PDF of the money flow exactly as it is filtered on screen.
public partial class SessionDetailViewModel
{
    private IReadOnlyList<FlowRow> _exportRows = Array.Empty<FlowRow>();

    public bool CanExport => HasData && ShowLines && _permissions.CanExport(AppModules.CashSessions);

    public string ExportTitle => "Cash Session Money Flow";

    public string? ExportScope => StoreName;

    public (DateTime From, DateTime To)? ExportPeriod => _session.OpenedAt is { } opened
        ? (opened.Date, (_session.ClosedAt ?? DateTime.Now).Date)
        : null;

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<FlowRow>()
        .DateTime("Time", r => r.At)
        .Text("Type", r => r.TypeText.Replace("\n", ", "))
        .Text("Bill / Ref No", r => r.RefNo)
        .Text("Party", r => r.Party)
        .Text("Note", r => r.Note)
        .Text("By", r => r.By)
        .Currency("Money In", r => r.MoneyIn, ExportTotal.Sum)
        .Currency("Money Out", r => r.MoneyOut, ExportTotal.Sum)
        .Currency("Drawer balance", r => r.Balance)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)> { ("Session", HeaderText) };
        if (Direction != FlowDirection.All) list.Add(("Show", Direction == FlowDirection.In ? "Money in" : "Money out"));
        if (SelectedGroup is { } group) list.Add(("Group", group.Label));
        if (SearchText.Trim().Length > 0) list.Add(("Search", SearchText.Trim()));
        return list;
    }

    public IReadOnlyList<ExportSection> ExportSections() =>
        new[] { new ExportSection("Session figures", Figures.Select(f => (f.Label, f.Value)).ToList()) };

    public void BeginExport() => _exportRows = Rows;

    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct) =>
        Task.FromResult(new ExportPage(
            _exportRows.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList(), _exportRows.Count));

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
