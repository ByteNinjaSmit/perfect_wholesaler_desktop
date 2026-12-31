using System.IO;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>The ledger on screen leaving it: print and PDF (server-built), Excel, WhatsApp.</summary>
public partial class PartyStatementViewModel
{
    private const string PrintTitle = "Statement of Account";
    private const string PdfDialogTitle = "Save party statement PDF";

    // Frozen when an export starts, so switching account meanwhile does not mix two parties in one file.
    private List<object> _exportRows = new();
    private List<(string, string)> _exportSummary = new();
    private string _exportTitle = PrintTitle;

    public bool HasLedger => Ledger != null;
    public bool CanSendWhatsApp => CanManage;

    /// <summary>Raised with the print job; the view shows it in the standard print preview.</summary>
    public event Action<PrintJob>? PrintPreviewRequested;

    private string FileStem() => string.Join("_", new[]
    {
        ExportFileName.Sanitize(PartyName),
        PartyStatementConstants.FileSlug,
        $"{_loadedFrom:yyyyMMdd}-{_loadedTo:yyyyMMdd}",
    }.Where(p => p.Length > 0));

    private string PeriodText => $"{ExportFormatting.FormatDate(_loadedFrom)} to {ExportFormatting.FormatDate(_loadedTo)}";

    [RelayCommand]
    private Task PrintAsync()
    {
        if (!HasLedger) return Task.CompletedTask;
        var (partyId, from, to, name, stem) = (_loadedPartyId, _loadedFrom, _loadedTo, PartyName, FileStem());
        return RunActionAsync("Preparing statement…", async () =>
        {
            var bytes = await _ledgers.DownloadPdfAsync(partyId, from, to);
            var job = new PrintJob
            {
                DocumentKey = PrintDocKeys.PartyStatement,
                Title = $"{PrintTitle} - {name}",
                FileStem = stem,
                Paper = PrintPaper.A4,
                NoDialog = true,
                Paginator = await PdfPagesPaginator.CreateAsync(bytes),
            };
            SetBusy(false);
            if (PrintPreviewRequested != null) PrintPreviewRequested.Invoke(job);
            else PrintOutput.Print(job);
        });
    }

    [RelayCommand]
    private Task SavePdfAsync()
    {
        if (!HasLedger) return Task.CompletedTask;
        var (partyId, from, to) = (_loadedPartyId, _loadedFrom, _loadedTo);
        var path = DialogService.PickSaveFile(PdfDialogTitle, PartyStatementConstants.PdfFilter,
            $"{FileStem()}.{PartyStatementConstants.PdfExtension}");
        if (path == null) return Task.CompletedTask;

        return RunActionAsync("Downloading PDF…", async () =>
        {
            await File.WriteAllBytesAsync(path, await _ledgers.DownloadPdfAsync(partyId, from, to));
            SetBusy(false);
            StatementDelivery.OpenSavedFile(path);
        });
    }

    [RelayCommand]
    private Task SendWhatsAppAsync()
    {
        if (!HasLedger || !CanSendWhatsApp) return Task.CompletedTask;
        var (partyId, from, to, name) = (_loadedPartyId, _loadedFrom, _loadedTo, PartyName);
        var target = MobileNumber.Length == 0 ? name : $"{name} ({MobileNumber})";
        if (!DialogService.Confirm($"Send the statement for {PeriodText} to {target} on WhatsApp?", "Send on WhatsApp"))
            return Task.CompletedTask;

        return RunActionAsync("Sending on WhatsApp…", async () =>
        {
            var result = await _ledgers.SendWhatsAppAsync(partyId, from, to);
            SetBusy(false);
            StatementDelivery.ReportWhatsApp(result, name);
        });
    }

    // ═══ Excel ══════════════════════════════════════════════════
    public static readonly IReadOnlyList<ExportColumn> LedgerColumns = ExportColumnBuilder.For<LedgerVoucher>()
        .Text("Date", v => v.DateText)
        .Text("Particulars", v => v.Particulars)
        .Text("Vch No", v => v.VchNo)
        .Text("Ref No", v => v.RefNo)
        .Text("Vch Type", v => v.VchType)
        .Text("Method", v => v.MethodText)
        .Text("Account", v => v.AccountName)
        .Text("By", v => v.PaidBy)
        .Currency("Debit", v => v.Debit, ExportTotal.Sum)
        .Currency("Credit", v => v.Credit, ExportTotal.Sum)
        .Currency("Balance", v => string.IsNullOrEmpty(v.BalanceSide) ? v.Balance : Math.Abs(v.Balance))
        .Text("Dr / Cr", v => v.BalanceSide)
        .Build();

    public bool CanExport => HasLedger && _permissions.CanExport(AppModules.Parties);
    public string ExportTitle => _exportTitle;
    public IReadOnlyList<ExportColumn> ExportColumns => LedgerColumns;
    public (DateTime From, DateTime To)? ExportPeriod => (_loadedFrom, _loadedTo);

    public void BeginExport()
    {
        _exportRows = Vouchers.Cast<object>().ToList();
        _exportTitle = $"{PrintTitle} - {PartyName}";
        _exportSummary = new List<(string, string)>
        {
            ("Party", PartyName),
            ("Details", PartyDetails),
            ("Period", PeriodText),
            ("Opening Balance", OpeningText),
            (BilledCaption, BilledText),
            (SettledCaption, SettledText),
            ("Closing Balance", $"{ClosingText} ({ClosingWords})"),
        };
    }

    public IReadOnlyList<(string, string)> ExportFilterSummary() => _exportSummary;

    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var slice = _exportRows.Skip(Math.Max(0, page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ExportPage(slice, _exportRows.Count));
    }

    [RelayCommand]
    private Task ExportExcelAsync()
    {
        if (!CanExport) return Task.CompletedTask;
        BeginExport(); // the title is read before the engine calls it
        return _exporter.ExportAsync(this, ExportFileType.Excel);
    }
}
