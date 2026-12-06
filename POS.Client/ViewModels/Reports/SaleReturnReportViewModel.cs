using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Sale Return Report. Every sale return in scope with its refund / exchange /
/// store-credit / exchange-due split. The shared filter bar is re-used: Status = return
/// status, Bill Type combo = return mode, Payment combo = settlement channel. Grid tabs
/// switch the server <c>view</c>; the summary cards always span the whole filtered set.
/// Store-scoped users are locked to their own store (base class + server token scope).
/// </summary>
public partial class SaleReturnReportViewModel : ReportListViewModel
{
    private readonly ISaleReturnReportService _report;
    private readonly ISalesService _sales;
    private readonly ICashBankService _cashBank;

    public ObservableCollection<SaleReturnReportRow> Rows { get; } = new();
    public ObservableCollection<SaleReturnCreditRow> CreditRows { get; } = new();
    [ObservableProperty] private SaleReturnReportRow? _selectedRow;
    [ObservableProperty] private SaleReturnReportSummary _summary = new();

    // ── Grid tabs ──────────────────────────────────────────────
    public ObservableCollection<FilterOption> Tabs { get; } = new()
    {
        new("All Returns", SaleReturnReportConstants.ViewAll),
        new("Refunds", SaleReturnReportConstants.ViewRefunds),
        new("Exchanges", SaleReturnReportConstants.ViewExchanges),
        new("Store Credit", SaleReturnReportConstants.ViewStoreCredit),
        new("Exchange Dues", SaleReturnReportConstants.ViewExchangeDues),
    };
    [ObservableProperty] private FilterOption? _selectedTab;

    private string CurrentView => SelectedTab?.Value ?? SaleReturnReportConstants.ViewAll;
    public bool IsCreditView => CurrentView == SaleReturnReportConstants.ViewStoreCredit;
    public bool IsDuesView => CurrentView == SaleReturnReportConstants.ViewExchangeDues;
    public bool IsReturnsView => !IsCreditView && !IsDuesView;
    public bool ShowReturnRows => !IsCreditView;

    /// <summary>Same permission the server's POST /sales/:id/settle requires (Sales ▸ update).</summary>
    public bool CanReceiveDue => Permissions.CanUpdate(AppModules.Sales);
    /// <summary>Receive is offered on every return tab (All / Refunds / Exchanges / Exchange Dues).</summary>
    public bool ShowReceiveDue => ShowReturnRows && CanReceiveDue;

    partial void OnSelectedTabChanged(FilterOption? value)
    {
        OnPropertyChanged(nameof(IsCreditView));
        OnPropertyChanged(nameof(IsDuesView));
        OnPropertyChanged(nameof(IsReturnsView));
        OnPropertyChanged(nameof(ShowReturnRows));
        OnPropertyChanged(nameof(ShowReceiveDue));
        if (!_ready) return;
        Page = 1;
        _ = ReloadAsync();
    }

    private bool _ready;

    protected override string ModuleKey => AppModules.Sales;
    public override string? WhatsAppShareReportType => ReportShareConstants.SaleReturn;
    public override string BillTypeFilterLabel => SaleReturnReportConstants.ModeFilterLabel;
    public override string PaymentFilterLabel => SaleReturnReportConstants.SettlementFilterLabel;
    /// <summary>The server field-picker export is the Sales module's registry — not this report.</summary>
    public override bool CanChooseFields => false;

    /// <summary>Raised so the view can open the read-only sale-return viewer.</summary>
    public event Action<SaleReturnDetail>? ViewReturnRequested;

    /// <summary>Raised so the view can open the printable sale-return slip.</summary>
    public event Action<SaleReturnPrintData>? PrintReturnRequested;

    /// <summary>Raised so the view can open the shared receive-payment window for an exchange due.</summary>
    public event Action<SaleSettlementViewModel>? ReceivePaymentRequested;

    public SaleReturnReportViewModel(
        ISaleReturnReportService report,
        ISalesService sales,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _report = report;
        _sales = sales;
        _cashBank = cashBank;

        Replace(StatusOptions, new FilterOption[]
        {
            new("All Status", ""),
            new("Completed", SaleReturnReportConstants.StatusCompleted),
            new("Cancelled", SaleReturnReportConstants.StatusCancelled),
        });
        Replace(BillTypeOptions, new FilterOption[]
        {
            new("All Modes", ""),
            new("Refund", SaleReturnReportConstants.ModeRefund),
            new("Even exchange", SaleReturnReportConstants.ModeEvenExchange),
            new("Exchange + diff", SaleReturnReportConstants.ModeExchangeWithDiff),
        });
        Replace(PaymentOptions, new FilterOption[]
        {
            new("All Settlements", ""),
            new("Cash", SaleReturnReportConstants.SettlementCash),
            new("UPI / Bank", SaleReturnReportConstants.SettlementBank),
            new("Store credit", SaleReturnReportConstants.SettlementWallet),
            new("Adjust next bill", SaleReturnReportConstants.SettlementAdjustNext),
            new("None / Pending", SaleReturnReportConstants.SettlementNone),
        });
        SelectedStatus = StatusOptions[0];
        SelectedBillType = BillTypeOptions[0];
        SelectedPayment = PaymentOptions[0];
        SelectedTab = Tabs[0];
        _ready = true;
    }

    private static void Replace(ObservableCollection<FilterOption> target, IEnumerable<FilterOption> items)
    {
        target.Clear();
        foreach (var i in items) target.Add(i);
    }

    private Task<SaleReturnReportResult> FetchAsync(ReportQuery query) =>
        _report.GetReportAsync(query, CurrentView, query.BillType, query.PaymentMethod);

    protected override async Task LoadAsync()
    {
        var result = await FetchAsync(BuildQuery());

        Rows.Clear();
        CreditRows.Clear();
        foreach (var r in result.Rows) Rows.Add(r);
        foreach (var c in result.CreditRows) CreditRows.Add(c);

        Summary = result.Summary;
        TotalCount = result.Total;
        TotalPages = Math.Max(1, result.TotalPages);
        Page = result.Page <= 0 ? Page : result.Page;
        ResultTotal = IsCreditView
            ? CreditRows.Sum(c => c.Issued)
            : Rows.Where(r => r.CountsTowardTotals).Sum(r => IsDuesView ? r.DueBalance : r.ReturnValue);
    }

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (IsCreditView || SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Loading return…");
        try
        {
            var detail = await _sales.GetSaleReturnByIdAsync(SelectedRow.Id);
            if (detail == null) { SetError("Sale return not found."); return; }
            ViewReturnRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>Reprint the selected return's slip (same layout as when it was created).</summary>
    [RelayCommand]
    private async Task PrintSelectedAsync()
    {
        if (IsCreditView || SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await _sales.GetSaleReturnByIdAsync(SelectedRow.Id);
            if (detail == null) { SetError("Sale return not found."); return; }
            PrintReturnRequested?.Invoke(SaleReturnModuleViewModel.BuildPrintFromDetail(detail));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>
    /// Exchange Dues ▸ Receive: collect the open due on the ORIGINAL bill through the existing
    /// sales settle endpoint + shared settlement form (cash / UPI / bank split, store-scoped
    /// accounts). Prefilled with this row's balance, capped at it; partial receipts allowed.
    /// </summary>
    [RelayCommand]
    private async Task ReceiveDueAsync(SaleReturnReportRow? row)
    {
        row ??= SelectedRow;
        if (!ShowReceiveDue || row == null) return;
        if (row.DueRaised <= SaleReturnReportConstants.MoneyEpsilon || row.IsCancelled)
        {
            DialogService.Info(SaleReturnReportConstants.ReceiveDueNoDue, SaleReturnReportConstants.ReceiveDueTitle);
            return;
        }
        if (string.IsNullOrWhiteSpace(row.OriginalSaleId))
        {
            DialogService.Warning(SaleReturnReportConstants.ReceiveDueNoBill, SaleReturnReportConstants.ReceiveDueTitle);
            return;
        }
        if (!row.HasOpenDue)
        {
            DialogService.Info(SaleReturnReportConstants.ReceiveDueNothingOpen, SaleReturnReportConstants.ReceiveDueTitle);
            return;
        }

        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _sales.GetDetailAsync(row.OriginalSaleId);
            if (detail == null) { DialogService.Error("Original bill not found.", SaleReturnReportConstants.ReceiveDueTitle); return; }
            if (!detail.HasPendingDue)
            {
                DialogService.Info(SaleReturnReportConstants.ReceiveDueNothingOpen, SaleReturnReportConstants.ReceiveDueTitle);
                return;
            }

            var settlement = new SaleSettlementViewModel(_sales, _cashBank, detail)
            {
                // Collect only this return's due (the bill may also carry other credit).
                AmountDue = Math.Min(row.DueBalance, detail.AmountDue),
            };
            SetBusy(false, string.Empty);
            ReceivePaymentRequested?.Invoke(settlement);
        }
        catch (Exception ex) { DialogService.Error(ex.Message, SaleReturnReportConstants.ReceiveDueTitle); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    /// <summary>Enter on a grid row: receive only when that row still has an open due (no nag otherwise).</summary>
    [RelayCommand]
    private Task ReceiveDueOnEnterAsync() =>
        SelectedRow?.HasOpenDue == true ? ReceiveDueAsync(SelectedRow) : Task.CompletedTask;

    // -- Export (Excel / PDF): the current tab --
    private static readonly IReadOnlyList<ExportColumn> ReturnColumns = ExportColumnBuilder.For<SaleReturnReportRow>()
        .DateTime("Date", r => r.ReturnDate)
        .Text("Return No", r => r.ReferenceNumber)
        .Text("Bill No", r => r.OriginalBillNo)
        .Text("Store", r => r.StoreName)
        .Text("Customer", r => r.CustomerName)
        .Text("Mobile", r => r.CustomerMobile)
        .Text("Mode", r => r.ModeLabel)
        .Decimal("Qty", r => r.CountsTowardTotals ? r.TotalQty : 0m, ExportTotal.Sum)
        .Currency("Return Value", r => r.CountsTowardTotals ? r.ReturnValue : 0m, ExportTotal.Sum)
        .Currency("Exchange Value", r => r.CountsTowardTotals ? r.ExchangeValue : 0m, ExportTotal.Sum)
        .Text("Settlement", r => r.SettlementLabel)
        .Currency("Cash Refund", r => r.CountsTowardTotals ? r.RefundCash : 0m, ExportTotal.Sum)
        .Currency("UPI/Bank Refund", r => r.CountsTowardTotals ? r.RefundBank : 0m, ExportTotal.Sum)
        .Currency("Store Credit", r => r.CountsTowardTotals ? r.RefundWallet : 0m, ExportTotal.Sum)
        .Currency("Adjust Next", r => r.CountsTowardTotals ? r.RefundAdjustNext : 0m, ExportTotal.Sum)
        .Currency("Collected Cash", r => r.CountsTowardTotals ? r.CollectCash : 0m, ExportTotal.Sum)
        .Currency("Collected UPI/Bank", r => r.CountsTowardTotals ? r.CollectBank : 0m, ExportTotal.Sum)
        .Currency("Due Received", r => r.CountsTowardTotals ? r.DueReceived : 0m, ExportTotal.Sum)
        .Currency("Due Balance", r => r.CountsTowardTotals ? r.DueBalance : 0m, ExportTotal.Sum)
        .Text("Settlement Status", r => r.SettlementStatusText)
        .Text("Return Status", r => r.Status)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> DueColumns = ExportColumnBuilder.For<SaleReturnReportRow>()
        .DateTime("Date", r => r.ReturnDate)
        .Text("Return No", r => r.ReferenceNumber)
        .Text("Bill No", r => r.OriginalBillNo)
        .Text("Store", r => r.StoreName)
        .Text("Customer", r => r.CustomerName)
        .Text("Mobile", r => r.CustomerMobile)
        .Currency("Due Raised", r => r.DueRaised, ExportTotal.Sum)
        .Currency("Received", r => r.DueReceived, ExportTotal.Sum)
        .Currency("Balance", r => r.DueBalance, ExportTotal.Sum)
        .Integer("Age (days)", r => r.AgeDays)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> CreditColumns = ExportColumnBuilder.For<SaleReturnCreditRow>()
        .Text("Customer", r => r.CustomerName)
        .Text("Mobile", r => r.CustomerMobile)
        .Integer("Returns", r => r.Returns, ExportTotal.Sum)
        .Currency("Store Credit Issued", r => r.WalletIssued, ExportTotal.Sum)
        .Currency("Adjust-Next Issued", r => r.AdjustNextIssued, ExportTotal.Sum)
        .Currency("Total Issued", r => r.Issued, ExportTotal.Sum)
        .Currency("Consumed", r => r.Consumed, ExportTotal.Sum)
        .Currency("Current Balance", r => r.CurrentBalance, ExportTotal.Sum)
        .Date("Last Return", r => r.LastReturnDate)
        .Build();

    public override string ExportTitle => $"{SaleReturnReportConstants.Title} - {SelectedTab?.Label ?? "All Returns"}";

    public override IReadOnlyList<ExportColumn> ExportColumns =>
        IsCreditView ? CreditColumns : IsDuesView ? DueColumns : ReturnColumns;

    public override IReadOnlyList<ExportSection> ExportSections()
    {
        static string Inr(decimal v) => ExportFormatting.FormatInr(v);
        var s = Summary;
        return new List<ExportSection>
        {
            new("Returns", new List<(string, string)>
            {
                ("Returns", s.Returns.Count.ToString()),
                ("Qty returned", s.Returns.Qty.ToString("#,##0.##")),
                ("Return value", Inr(s.Returns.ReturnValue)),
                ("Net sales return (Day Book)", Inr(s.Returns.NetReturnValue)),
                ("Cancelled", $"{s.Returns.CancelledCount} ({Inr(s.Returns.CancelledValue)})"),
            }),
            new("Refunds / Settlement", new List<(string, string)>
            {
                ("Cash refund", Inr(s.Refunds.Cash)),
                ("UPI / Bank refund", Inr(s.Refunds.BankUpi)),
                ("Store credit issued", Inr(s.Refunds.StoreCredit)),
                ("Adjust next bill", Inr(s.Refunds.AdjustNext)),
                ("Pending", Inr(s.Refunds.Pending)),
            }),
            new("Exchanges", new List<(string, string)>
            {
                ("Exchanges", $"{s.Exchanges.Count} ({s.Exchanges.EvenCount} even)"),
                ("Exchange value", Inr(s.Exchanges.ExchangeValue)),
                ("Collected cash", Inr(s.Exchanges.CollectedCash)),
                ("Collected UPI / Bank", Inr(s.Exchanges.CollectedBankUpi)),
                ("Paid from store credit", Inr(s.Exchanges.CollectedStoreCredit)),
                ("Due raised", Inr(s.Exchanges.DueRaised)),
                ("Due received", Inr(s.Exchanges.DueReceived)),
                ("Due outstanding", Inr(s.Exchanges.DueOutstanding)),
            }),
            new("Cash & Bank", new List<(string, string)>
            {
                ("Net cash", Inr(s.CashBank.NetCash)),
                ("Net UPI / Bank", Inr(s.CashBank.NetBank)),
            }),
        };
    }

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var result = await FetchAsync(query);
        var rows = IsCreditView ? result.CreditRows.Cast<object>().ToList() : result.Rows.Cast<object>().ToList();
        return new ExportPage(rows, result.Total);
    }
}
