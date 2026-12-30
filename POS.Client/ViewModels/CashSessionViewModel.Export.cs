using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels;

// Excel / PDF of the session list, with the same live figures as the grid.
public partial class CashSessionViewModel
{
    public bool CanExport => _permissions.CanExport(AppModules.CashSessions);

    public string ExportTitle => "Cash Tally Sessions";

    // An open session has no counted cash or difference yet: those cells stay blank.
    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<CashSession>()
        .Text("Date", s => s.SessionDateDisplay)
        .Text("Store", s => s.StoreName)
        .Text("Account", s => s.LinkedAccountName)
        .Text("Status", s => s.StatusLabel)
        .Currency("Opening", s => s.OpeningCash, ExportTotal.Sum)
        .Currency("Cash In", s => s.CashInValue, ExportTotal.Sum)
        .Currency("Cash Out", s => s.CashOutValue, ExportTotal.Sum)
        .Currency("Expected", s => s.ExpectedValue, ExportTotal.Sum)
        .Currency("Counted", s => s.IsOpen ? null : s.ActualClosingCash, ExportTotal.Sum)
        .Currency("Difference", s => s.IsOpen ? null : s.Difference, ExportTotal.Sum)
        .Text("Opened By", s => s.OpenedByName)
        .Text("Closed By", s => s.ClosedByName)
        .Text("Notes", s => s.Notes)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (IsSuperAdmin && SelectedStore != null) list.Add(("Store", SelectedStore.Name));
        else if (!string.IsNullOrEmpty(ScopeLabel)) list.Add(("Store", ScopeLabel));
        if (!string.IsNullOrEmpty(SelectedStatusFilter?.Value)) list.Add(("Status", SelectedStatusFilter.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var result = await FetchSessionsAsync(page, pageSize);
        return new ExportPage(result.Items.Cast<object>().ToList(), result.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
