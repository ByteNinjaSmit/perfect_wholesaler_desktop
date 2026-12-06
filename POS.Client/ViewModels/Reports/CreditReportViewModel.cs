using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reports ▸ Credit — Sale / Return. Every sale bill that was (or is) on credit with what was paid at
/// billing, what came in later and what is still due, plus a dated payment trail of the selected bill;
/// and the sale-return exchange dues. From here the owner can view, print and receive a payment.
/// Tabs: Due · Settled · All · Sale Return Dues. Store scope is enforced by the server and base class.
/// </summary>
public partial class CreditReportViewModel : ReportListViewModel
{
    private readonly ICreditSaleReportService _credit;
    private readonly ISaleReturnReportService _returns;
    private readonly ISalesService _sales;
    private readonly ICashBankService _cashBank;

    public ObservableCollection<CreditSaleRow> Rows { get; } = new();
    public ObservableCollection<SaleReturnReportRow> ReturnRows { get; } = new();
    [ObservableProperty] private CreditSaleRow? _selectedRow;
    [ObservableProperty] private SaleReturnReportRow? _selectedReturnRow;
    [ObservableProperty] private CreditSaleSummary _summary = new();
    [ObservableProperty] private SaleReturnReportSummary _returnSummary = new();

    public ObservableCollection<CreditPaymentEvent> SelectedPayments { get; } = new();

    // ── Tabs ───────────────────────────────────────────────────
    public ObservableCollection<FilterOption> Tabs { get; } = new()
    {
        new("Due", CreditReportConstants.TabDue),
        new("Settled", CreditReportConstants.TabSettled),
        new("All Credit Bills", CreditReportConstants.TabAll),
        new("Sale Return Dues", CreditReportConstants.TabReturnDues),
    };
    [ObservableProperty] private FilterOption? _selectedTab;

    private string CurrentTab => SelectedTab?.Value ?? CreditReportConstants.TabDue;
    public bool IsReturnDuesTab => CurrentTab == CreditReportConstants.TabReturnDues;
    public bool IsSalesTab => !IsReturnDuesTab;

    private bool _ready;

    partial void OnSelectedTabChanged(FilterOption? value)
    {
        OnPropertyChanged(nameof(IsReturnDuesTab));
        OnPropertyChanged(nameof(IsSalesTab));
        if (!_ready) return;
        Page = 1;
        _ = ReloadAsync();
    }

    partial void OnSelectedRowChanged(CreditSaleRow? value)
    {
        SelectedPayments.Clear();
        if (value == null) return;
        foreach (var p in value.Payments) SelectedPayments.Add(p);
    }

    protected override string ModuleKey => AppModules.Sales;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool CanChooseFields => false;

    /// <summary>Same permission the server's POST /sales/:id/settle needs (Sales ▸ update).</summary>
    public bool CanReceive => Permissions.CanUpdate(AppModules.Sales);

    public event Action<SaleDetail>? ViewSaleRequested;
    public event Action<SalesPrintData>? PrintSaleRequested;
    public event Action<SaleSettlementViewModel>? ReceivePaymentRequested;
    public event Action<SaleReturnDetail>? ViewReturnRequested;
    public event Action<SaleReturnPrintData>? PrintReturnRequested;

    public CreditReportViewModel(
        ICreditSaleReportService credit,
        ISaleReturnReportService returns,
        ISalesService sales,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _credit = credit;
        _returns = returns;
        _sales = sales;
        _cashBank = cashBank;
        SelectedTab = Tabs[0];
        _ready = true;
    }

    private string ResolveStoreName(string? storeId) =>
        string.IsNullOrWhiteSpace(storeId)
            ? "Central / Online"
            : (StoreNames.TryGetValue(storeId, out var name) ? name : "—");

    // ── Load ───────────────────────────────────────────────────
    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        if (IsReturnDuesTab)
        {
            var result = await _returns.GetReportAsync(query, SaleReturnReportConstants.ViewExchangeDues, null, null);
            ReturnRows.Clear();
            foreach (var r in result.Rows) ReturnRows.Add(r);
            ReturnSummary = result.Summary;
            TotalCount = result.Total;
            TotalPages = Math.Max(1, result.TotalPages);
            Page = result.Page <= 0 ? Page : result.Page;
            ResultTotal = ReturnRows.Where(r => r.CountsTowardTotals).Sum(r => r.DueBalance);
            return;
        }

        var credit = await _credit.GetReportAsync(query, CurrentTab);
        Rows.Clear();
        foreach (var r in credit.Rows) Rows.Add(r);
        Summary = credit.Summary;
        TotalCount = credit.Total;
        TotalPages = Math.Max(1, credit.TotalPages);
        Page = credit.Page <= 0 ? Page : credit.Page;
        ResultTotal = Rows.Sum(r => r.Due);
        SelectedRow = Rows.FirstOrDefault();
    }

    // ── Sales tab actions ──────────────────────────────────────
    private async Task<SaleDetail?> LoadDetailAsync(CreditSaleRow row)
    {
        var detail = await _sales.GetDetailAsync(row.Id);
        if (detail == null) SetError("Sale not found.");
        return detail;
    }

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (SelectedRow == null) return;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await LoadDetailAsync(SelectedRow);
            if (detail != null) ViewSaleRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>The settlement view-model for the viewer's embedded Receive button (null when nothing is due).</summary>
    public SaleSettlementViewModel? CreateSettlement(SaleDetail detail) =>
        detail.HasPendingDue && CanReceive ? new SaleSettlementViewModel(_sales, _cashBank, detail) : null;

    [RelayCommand]
    private async Task PrintSelectedAsync()
    {
        if (SelectedRow == null) return;
        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await LoadDetailAsync(SelectedRow);
            if (detail != null)
                PrintSaleRequested?.Invoke(SaleReceiptBuilder.FromDetail(detail, ResolveStoreName(SelectedRow.StoreId)));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>Opens the print window for a bill (used by Receive ▸ F3 Save &amp; Print, after the payment is posted).</summary>
    public async Task PrintSaleAsync(string saleId)
    {
        try
        {
            var detail = await _sales.GetDetailAsync(saleId);
            if (detail != null)
                PrintSaleRequested?.Invoke(SaleReceiptBuilder.FromDetail(detail, ResolveStoreName(detail.StoreId)));
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>Receive a payment against the selected credit bill via the shared settlement window.</summary>
    [RelayCommand]
    private async Task ReceiveSelectedAsync(CreditSaleRow? row)
    {
        row ??= SelectedRow;
        if (row == null || !CanReceive) return;
        if (!row.HasDue)
        {
            DialogService.Info(CreditReportConstants.ReceiveNothingOpen, CreditReportConstants.ReceiveTitle);
            return;
        }
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await LoadDetailAsync(row);
            if (detail == null) return;
            if (!detail.HasPendingDue)
            {
                DialogService.Info(CreditReportConstants.ReceiveNothingOpen, CreditReportConstants.ReceiveTitle);
                return;
            }
            SetBusy(false, string.Empty);
            ReceivePaymentRequested?.Invoke(new SaleSettlementViewModel(_sales, _cashBank, detail) { PrintEnabled = true });
        }
        catch (Exception ex) { DialogService.Error(ex.Message, CreditReportConstants.ReceiveTitle); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    // ── Sale Return Dues tab actions ───────────────────────────
    [RelayCommand]
    private async Task ViewReturnAsync()
    {
        if (SelectedReturnRow == null || string.IsNullOrEmpty(SelectedReturnRow.Id)) return;
        SetBusy(true, "Loading return…");
        try
        {
            var detail = await _sales.GetSaleReturnByIdAsync(SelectedReturnRow.Id);
            if (detail == null) { SetError("Sale return not found."); return; }
            ViewReturnRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private async Task PrintReturnAsync()
    {
        if (SelectedReturnRow == null || string.IsNullOrEmpty(SelectedReturnRow.Id)) return;
        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await _sales.GetSaleReturnByIdAsync(SelectedReturnRow.Id);
            if (detail == null) { SetError("Sale return not found."); return; }
            PrintReturnRequested?.Invoke(SaleReturnModuleViewModel.BuildPrintFromDetail(detail));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>Collect this return's exchange due on the ORIGINAL bill (same flow as the Sale Return Report).</summary>
    [RelayCommand]
    private async Task ReceiveReturnDueAsync(SaleReturnReportRow? row)
    {
        row ??= SelectedReturnRow;
        if (row == null || !CanReceive) return;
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
            SetBusy(false, string.Empty);
            ReceivePaymentRequested?.Invoke(new SaleSettlementViewModel(_sales, _cashBank, detail)
            {
                AmountDue = Math.Min(row.DueBalance, detail.AmountDue),
            });
        }
        catch (Exception ex) { DialogService.Error(ex.Message, SaleReturnReportConstants.ReceiveDueTitle); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF): the current tab ──────────────────
    private static readonly IReadOnlyList<ExportColumn> CreditColumns = ExportColumnBuilder.For<CreditSaleRow>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Bill Date", r => r.BillDate)
        .Text("Customer", r => r.CustomerName)
        .Text("Mobile", r => r.CustomerMobile)
        .Text("Store", r => r.StoreName)
        .Currency("Bill Total", r => r.Total, ExportTotal.Sum)
        .Currency("Paid At Billing", r => r.PaidAtBill, ExportTotal.Sum)
        .Currency("Received Later", r => r.SettledLater, ExportTotal.Sum)
        .Currency("Due", r => r.Due, ExportTotal.Sum)
        .Integer("Age (days)", r => r.AgeDays)
        .Text("Last Payment", r => r.LastPaymentText)
        .Text("Status", r => r.StatusLabel)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> ReturnDueColumns = ExportColumnBuilder.For<SaleReturnReportRow>()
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

    public override string ExportTitle => $"{CreditReportConstants.Title} - {SelectedTab?.Label ?? "Due"}";
    public override IReadOnlyList<ExportColumn> ExportColumns => IsReturnDuesTab ? ReturnDueColumns : CreditColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        if (IsReturnDuesTab)
        {
            var r = await _returns.GetReportAsync(query, SaleReturnReportConstants.ViewExchangeDues, null, null);
            return new ExportPage(r.Rows.Cast<object>().ToList(), r.Total);
        }
        var c = await _credit.GetReportAsync(query, CurrentTab);
        return new ExportPage(c.Rows.Cast<object>().ToList(), c.Total);
    }
}
