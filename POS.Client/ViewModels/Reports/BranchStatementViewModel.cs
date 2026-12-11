using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Branch STATEMENT window of Reports ▸ Franchise Sale List ▸ Branch Accounts: the branch's receivable ledger —
/// every bill raised on it (debit) and every payment received (credit, with the head-office Cash &amp; Bank account and
/// the receiving user) in date order with a running balance. Date range = shared quick chips or From / To
/// (default: the financial year to today). Export (Excel / PDF) and Print (shared preview) act on what is displayed.
/// </summary>
public partial class BranchStatementViewModel : BaseViewModel, IExportableList
{
    public const string TitlePrefix = "Branch Statement — ";
    public const string PrintTitle = "Branch Statement";
    public const string ExportSlug = "branch-statement";
    public const string RangeOrderMessage = "The From date cannot be after the To date.";
    public const string RangeTooLongMessage = "The statement period cannot be longer than 366 days.";
    public const string EmptyRowsMessage = "No bills or payments in this period.";
    public const int MaxRangeDays = 366;
    /// <summary>The detailed ledger runs across financial years, so it allows a much longer period.</summary>
    public const int MaxLedgerRangeDays = 1827;
    public const string LedgerRangeTooLongMessage = "The ledger period cannot be longer than 5 years.";
    private const string ApiDateFormat = "yyyy-MM-dd";

    private readonly IFranchiseSalesService _franchise;
    private readonly ITabularExportService _exporter;
    private readonly IPermissionService _permissions;
    private readonly IAuthService _auth;
    private readonly string _storeId;
    private readonly string? _financialYearId;

    public string BranchName { get; }
    public string WindowTitle => TitlePrefix + BranchName;

    /// <summary>Quick range chips (Today … Last Year); the whole financial year has its own button.</summary>
    public IReadOnlyList<DateRangeChip> PresetChips { get; } = DateRangePresets.Options
        .Where(o => o.Preset is not (DateRangePreset.Custom or DateRangePreset.AllTime))
        .Select(o => new DateRangeChip(o)).ToList();

    [ObservableProperty] private DateTime? _dateFrom;
    [ObservableProperty] private DateTime? _dateTo;

    public ObservableCollection<FranchiseBranchStatementRow> Rows { get; } = new();

    [ObservableProperty] private FranchiseBranchStatement _statement = new();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowGrid))] private bool _hasStatement;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(ShowGrid))] private bool _hasRows;
    [ObservableProperty] private string _periodText = string.Empty;

    public decimal Opening => Statement.Opening;
    public decimal TotalDebit => Statement.Totals.Debit;
    public decimal TotalCredit => Statement.Totals.Credit;
    public decimal Closing => Statement.Closing;
    public string FinancialYearName => Statement.Period.FinancialYear;

    public bool ShowGrid => HasRows;
    public bool ShowEmpty => HasStatement && !HasRows;
    public string EmptyMessage => EmptyRowsMessage;

    /// <summary>Raised with the print job; the window shows it in the standard print preview.</summary>
    public event Action<PrintJob>? PrintPreviewRequested;

    public BranchStatementViewModel(
        IFranchiseSalesService franchise,
        ITabularExportService exporter,
        IPermissionService permissions,
        IAuthService auth,
        FranchiseBranchAccount branch,
        string? financialYearId)
    {
        _franchise = franchise;
        _exporter = exporter;
        _permissions = permissions;
        _auth = auth;
        _storeId = branch.StoreId;
        BranchName = branch.StoreName;
        _financialYearId = financialYearId;
    }

    // ═══ Load ═══════════════════════════════════════════════════
    /// <summary>Loads the statement for the From / To on screen (both empty = the financial year to today).</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        if (!ValidateRange(out var message)) { DialogService.Warning(message); return; }

        SetBusy(true, "Loading statement…");
        try
        {
            // The summary statement is capped at a year; a longer period is ledger-only.
            if (IsDetailed && ExceedsSummaryRange)
            {
                ClearSummary();
            }
            else
            {
                var data = await _franchise.GetBranchStatementAsync(_storeId, DateFrom?.Date, DateTo?.Date, _financialYearId);
                ApplyStatement(data);
            }
            if (IsDetailed) await LoadLedgerAsync();
            SetBusy(false);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>The financial year to date: clear the range and let the server default it.</summary>
    [RelayCommand]
    private Task UseFinancialYearAsync()
    {
        DateFrom = null;
        DateTo = null;
        Highlight(null);
        return LoadAsync();
    }

    [RelayCommand]
    private Task SelectPresetAsync(DateRangeChip? chip)
    {
        if (chip == null) return Task.CompletedTask;
        var range = DateRangePresets.Resolve(chip.Preset, IstDateTime.Today);
        if (range == null) return Task.CompletedTask;
        DateFrom = range.Value.From;
        DateTo = range.Value.To;
        Highlight(chip.Preset);
        return LoadAsync();
    }

    private void Highlight(DateRangePreset? preset)
    {
        foreach (var chip in PresetChips) chip.IsActive = preset.HasValue && chip.Preset == preset.Value;
    }

    /// <summary>Both dates empty = FY default; otherwise From must not follow To and the span is capped (server limit).</summary>
    public bool ValidateRange(out string message)
    {
        message = string.Empty;
        if (DateFrom is not { } from || DateTo is not { } to) return true;
        if (from.Date > to.Date) { message = RangeOrderMessage; return false; }
        if (IsDetailed)
        {
            if ((to.Date - from.Date).TotalDays >= MaxLedgerRangeDays) { message = LedgerRangeTooLongMessage; return false; }
        }
        else if (ExceedsSummaryRange) { message = RangeTooLongMessage; return false; }
        return true;
    }

    private bool ExceedsSummaryRange =>
        DateFrom is { } from && DateTo is { } to && (to.Date - from.Date).TotalDays >= MaxRangeDays;

    private void ClearSummary()
    {
        Rows.Clear();
        Statement = new FranchiseBranchStatement();
        HasRows = false;
        HasStatement = false;
        PeriodText = $"{FormatDay(DateFrom)} to {FormatDay(DateTo)}";
        RaiseStatementFigures();
        ClearLedger();
    }

    private void RaiseStatementFigures()
    {
        OnPropertyChanged(nameof(Opening));
        OnPropertyChanged(nameof(TotalDebit));
        OnPropertyChanged(nameof(TotalCredit));
        OnPropertyChanged(nameof(Closing));
        OnPropertyChanged(nameof(FinancialYearName));
    }

    /// <summary>Show a loaded statement: rows, header figures, and the period the server actually used.</summary>
    public void ApplyStatement(FranchiseBranchStatement data)
    {
        Rows.Clear();
        foreach (var row in data.Rows) Rows.Add(row);
        Statement = data;
        HasRows = Rows.Count > 0;
        HasStatement = true;

        if (DateTime.TryParseExact(data.Period.From, ApiDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)) DateFrom = from;
        if (DateTime.TryParseExact(data.Period.To, ApiDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var to)) DateTo = to;
        PeriodText = $"{FormatDay(DateFrom)} to {FormatDay(DateTo)}";

        RaiseStatementFigures();
        ClearLedger();
    }

    private static string FormatDay(DateTime? d) => d.HasValue ? ExportFormatting.FormatDate(d.Value) : string.Empty;

    // ═══ Print (shared PrintOutput pipeline, preview first) ═════
    private static readonly IReadOnlyList<ExportColumn> StatementColumns = ExportColumnBuilder.For<FranchiseBranchStatementRow>()
        .DateTime("Date & Time", r => r.Date)
        .Text("Type", r => r.TypeLabel)
        .Text("Ref", r => r.RefNo)
        .Text("Particulars", r => r.Particulars)
        .Text("Method", r => r.MethodLabel)
        .Text("Account", r => r.AccountName)
        .Text("Received By", r => r.ReceivedBy)
        .Text("Note", r => r.Detail)
        .Currency("Debit", r => r.Debit, ExportTotal.Sum)
        .Currency("Credit", r => r.Credit, ExportTotal.Sum)
        .Currency("Balance", r => r.Balance)
        .Build();

    /// <summary>Prints what is on screen: the detailed ledger, else the summary statement.</summary>
    [RelayCommand]
    private async Task PrintAsync()
    {
        if (ShowLedger) await PrintLedgerAsync();
        else PrintSummary();
    }

    private void PrintSummary()
    {
        if (!HasStatement) return;
        try
        {
            var doc = new ExportDocument(PrintTitle, ExportSlug, ExportFilterSummary(),
                new[] { new ExportSheet(PrintTitle, StatementColumns, Rows.Cast<object>().ToList()) });
            var user = _auth.CurrentUser;
            var business = string.IsNullOrWhiteSpace(PrintBranding.BusinessName) ? "Perfect Wholesaler" : PrintBranding.BusinessName;
            var by = string.IsNullOrWhiteSpace(user?.FullName) ? user?.Username : user.FullName;
            var header = new ExportHeader(business, PrintBranding.BusinessGstin, by ?? string.Empty, ExportFormatting.NowIst());
            var job = new PrintJob
            {
                Title = $"{PrintTitle} - {BranchName}",
                FileStem = doc.FileSlug,
                Paper = PrintPaper.A4,
                NoDialog = true,
                Paginator = new PdfTablePaginator(doc, header),
                DocumentKey = Constants.PrintDocKeys.BranchStatement,
            };
            ShowPrintJob(job);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private void ShowPrintJob(PrintJob job)
    {
        if (PrintPreviewRequested != null) PrintPreviewRequested.Invoke(job);
        else PrintOutput.Print(job);
    }

    // ═══ Export (Excel / PDF) ═══════════════════════════════════
    public bool CanExport => _permissions.CanExport(AppModules.Sales);
    public string ExportTitle => $"{PrintTitle} - {BranchName}";
    public IReadOnlyList<ExportColumn> ExportColumns => StatementColumns;
    public string ExportFileSlug => $"{ExportSlug}-{ExportFileName.Sanitize(BranchName)}";
    public (DateTime From, DateTime To)? ExportPeriod => DateFrom.HasValue && DateTo.HasValue ? (DateFrom.Value, DateTo.Value) : null;

    public IReadOnlyList<(string, string)> ExportFilterSummary() => new List<(string, string)>
    {
        ("Branch", BranchName),
        ("Period", PeriodText),
        ("Financial Year", FinancialYearName),
        ("Opening Balance", ExportFormatting.FormatInr(Opening)),
        ("Total Sales (Debit)", ExportFormatting.FormatInr(TotalDebit)),
        ("Total Received (Credit)", ExportFormatting.FormatInr(TotalCredit)),
        ("Closing Outstanding", ExportFormatting.FormatInr(Closing)),
    };

    /// <summary>The statement is already in memory: serve the requested page of it.</summary>
    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var slice = Rows.Skip(Math.Max(0, page - 1) * pageSize).Take(pageSize).Cast<object>().ToList();
        return Task.FromResult(new ExportPage(slice, Rows.Count));
    }

    [RelayCommand] private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);
    [RelayCommand] private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
