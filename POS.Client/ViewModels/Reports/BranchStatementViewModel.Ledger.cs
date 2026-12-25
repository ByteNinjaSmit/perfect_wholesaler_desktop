using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Detailed ledger half of the branch statement window: the item-level ledger (all financial years plus the entered
/// old balance), its server-built PDF (save / print / WhatsApp) and the head-office old-balance entry.
/// </summary>
public partial class BranchStatementViewModel
{
    public const string LedgerTitle = "Franchise Ledger";
    private const string LedgerFilePrefix = "Ledger";
    private const string SavePdfTitle = "Save ledger PDF";
    private const string FileDateFormat = "yyyy-MM-dd";

    private DateTime _ledgerFrom;
    private DateTime _ledgerTo;
    private int _ledgerRequest;

    [ObservableProperty] private bool _isDetailed = true;
    [ObservableProperty] private FranchiseLedger? _ledger;

    public ObservableCollection<FranchiseLedgerVoucher> Vouchers { get; } = new();

    /// <summary>Set by the window: shows the old-balance dialog; null result = cancelled.</summary>
    public Func<FranchiseOpeningBalance, FranchiseOpeningBalance?>? EditOpeningBalance { get; set; }

    /// <summary>Raised after the old balance was saved, so the report behind the window can refresh.</summary>
    public event Action? OldBalanceSaved;

    public bool ShowLedger => IsDetailed && Ledger != null;
    public bool ShowSummary => !ShowLedger;
    public bool CanPrint => HasStatement || ShowLedger;
    public bool ShowSummaryGrid => ShowSummary && ShowGrid;
    public bool ShowSummaryEmpty => ShowSummary && ShowEmpty;

    public decimal ShownOpening => ShowLedger ? Ledger!.OpeningBalance : Opening;
    public decimal ShownDebit => ShowLedger ? Ledger!.Totals.Debit : TotalDebit;
    public decimal ShownCredit => ShowLedger ? Ledger!.Totals.Credit : TotalCredit;
    public decimal ShownClosing => ShowLedger ? Ledger!.ClosingBalance : Closing;

    private bool IsHeadOfficeEditor => _permissions.IsCentralUser && _permissions.CanUpdate(AppModules.FranchiseSales);
    public bool CanSaveLedgerPdf => ShowLedger && CanExport;
    public bool CanSendLedgerWhatsApp => ShowLedger && IsHeadOfficeEditor;
    public bool CanEditOpeningBalance => IsHeadOfficeEditor;

    private async Task LoadLedgerAsync()
    {
        if (DateFrom is not { } from || DateTo is not { } to) return;
        var request = ++_ledgerRequest;
        var data = await _franchise.GetLedgerAsync(_storeId, from.Date, to.Date);
        if (request != _ledgerRequest) return; // a newer period was asked for meanwhile
        _ledgerFrom = from.Date;
        _ledgerTo = to.Date;
        ApplyLedger(data);
    }

    /// <summary>Show a loaded ledger exactly as the server computed it.</summary>
    public void ApplyLedger(FranchiseLedger data)
    {
        Vouchers.Clear();
        foreach (var voucher in data.Vouchers) Vouchers.Add(voucher);
        Ledger = data;
    }

    private void ClearLedger()
    {
        _ledgerRequest++;
        Vouchers.Clear();
        Ledger = null;
        RaiseViewState();
    }

    partial void OnLedgerChanged(FranchiseLedger? value) => RaiseViewState();

    partial void OnIsDetailedChanged(bool value)
    {
        RaiseViewState();
        if (value && Ledger == null && HasStatement) _ = RunLedgerActionAsync("Loading ledger…", LoadLedgerAsync);
        // Leaving a long ledger-only period: the summary was never loaded, so load (or refuse) it now.
        else if (!value && !HasStatement && Ledger != null) _ = LoadAsync();
    }

    private void RaiseViewState()
    {
        foreach (var name in new[]
                 {
                     nameof(ShowLedger), nameof(ShowSummary), nameof(ShowSummaryGrid), nameof(ShowSummaryEmpty),
                     nameof(ShownOpening), nameof(ShownDebit), nameof(ShownCredit), nameof(ShownClosing),
                     nameof(CanSaveLedgerPdf), nameof(CanSendLedgerWhatsApp), nameof(CanPrint),
                 })
            OnPropertyChanged(name);
    }

    private async Task RunLedgerActionAsync(string busyText, Func<Task> action)
    {
        if (IsBusy) return;
        SetBusy(true, busyText);
        try
        {
            await action();
            SetBusy(false);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private string LedgerFileStem() =>
        $"{LedgerFilePrefix}-{ExportFileName.Sanitize(BranchName)}-" +
        $"{_ledgerFrom.ToString(FileDateFormat)}-to-{_ledgerTo.ToString(FileDateFormat)}";

    private Task PrintLedgerAsync() => RunLedgerActionAsync("Preparing ledger…", async () =>
    {
        var bytes = await _franchise.DownloadLedgerPdfAsync(_storeId, _ledgerFrom, _ledgerTo);
        ShowPrintJob(new PrintJob
        {
            Title = $"{LedgerTitle} - {BranchName}",
            FileStem = LedgerFileStem(),
            Paper = PrintPaper.A4,
            NoDialog = true,
            Paginator = await PdfPagesPaginator.CreateAsync(bytes),
            DocumentKey = PrintDocKeys.BranchStatement,
        });
    });

    [RelayCommand]
    private async Task SaveLedgerPdfAsync()
    {
        if (!CanSaveLedgerPdf) return;
        var path = DialogService.PickSaveFile(SavePdfTitle, PartyStatementConstants.PdfFilter,
            $"{LedgerFileStem()}.{PartyStatementConstants.PdfExtension}");
        if (path == null) return;

        await RunLedgerActionAsync("Downloading PDF…", async () =>
        {
            var bytes = await _franchise.DownloadLedgerPdfAsync(_storeId, _ledgerFrom, _ledgerTo);
            await File.WriteAllBytesAsync(path, bytes);
            StatementDelivery.OpenSavedFile(path);
        });
    }

    [RelayCommand]
    private async Task SendLedgerWhatsAppAsync()
    {
        if (!CanSendLedgerWhatsApp) return;
        var mobile = Ledger!.Party.Mobile;
        var target = string.IsNullOrWhiteSpace(mobile) ? BranchName : $"{BranchName} ({mobile})";
        if (!DialogService.Confirm($"Send the ledger for {PeriodText} to {target} on WhatsApp?", "Send on WhatsApp"))
            return;

        await RunLedgerActionAsync("Sending on WhatsApp…", async () =>
            StatementDelivery.ReportWhatsApp(
                await _franchise.SendLedgerWhatsAppAsync(_storeId, _ledgerFrom, _ledgerTo), BranchName));
    }

    [RelayCommand]
    private async Task EditOldBalanceAsync()
    {
        if (!CanEditOpeningBalance || EditOpeningBalance == null) return;
        try
        {
            var edited = EditOpeningBalance(await _franchise.GetOpeningBalanceAsync(_storeId));
            if (edited == null) return;
            await _franchise.SaveOpeningBalanceAsync(_storeId, edited);
            OldBalanceSaved?.Invoke();
            await LoadAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }
}
