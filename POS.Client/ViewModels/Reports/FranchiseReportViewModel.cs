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
/// Franchise Sale List report. Lists warehouse → store franchise sales for the
/// chosen financial year, with read-only view and per-bill copy printing.
///   • Sale invoice (warehouse copy)  — super admin only.
///   • Purchase invoice (store copy)   — every scoped store user (their own store).
/// The store filter here selects the buyer franchise/store; a scoped user only ever
/// sees their own store's rows (enforced by the report base's <c>EffectiveStoreId</c>).
/// </summary>
public partial class FranchiseReportViewModel : ReportListViewModel
{
    private readonly IFranchiseSalesService _franchise;
    private readonly ICashBankService _cashBank;
    private readonly ITabularExportService _statementExporter;
    private readonly IAuthService _statementAuth;
    private string _warehouseName = "Warehouse (Central)";

    public ObservableCollection<FranchiseSaleListItem> Rows { get; } = new();
    [ObservableProperty] private FranchiseSaleListItem? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderSummary))]
    private SalesReportSummary _summary = new();

    // ── Branch Accounts tab ─────────────────────────────────────
    private const string BranchAccountsExportTitle = "Franchise Branch Accounts";
    private const string ReceiveTitle = "Receive Payment";
    public const string EnterOldBalancePrompt = "No dues are entered for this branch. Enter its old balance now?";

    /// <summary>False = "Bills" grid, true = "Branch Accounts" grid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBills), nameof(ExportTitle), nameof(ExportColumns), nameof(HeaderSummary), nameof(ShowOldBalanceNote))]
    private bool _showBranchAccounts;

    public bool ShowBills => !ShowBranchAccounts;

    public const string OldBalanceNote = "Cash / Bank / UPI received also include old balance receipts.";

    /// <summary>The stats strip of the active tab: Branch Accounts shows its own totals, which include old balances.</summary>
    public SalesReportSummary HeaderSummary => ShowBranchAccounts && !Accounts.HasError
        ? new SalesReportSummary
        {
            TotalBills = Accounts.Totals.Bills,
            TotalRevenue = Accounts.Totals.Sales,
            TotalPaid = Accounts.Totals.Received,
            TotalUnpaid = Accounts.Totals.Outstanding,
        }
        : Summary;

    /// <summary>Bills tab: "Received" counts bills only, while the cash / bank / UPI figures also hold old-balance money.</summary>
    public bool ShowOldBalanceNote => ShowBills && Accounts.Totals.OldBalance != 0m;

    /// <summary>Branch accounts: rows, grand totals (cash / bank / UPI received feed the stats strip), selection, inline error.</summary>
    public BillAccountsState<FranchiseBranchAccount> Accounts { get; } = new();

    /// <summary>Money history of the selected bill (lazy-loaded; a newer selection cancels the older load).</summary>
    public BillPaymentLegsState Payments { get; } = new();

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Raised so the view can open the read-only franchise-sale viewer.</summary>
    public event Action<SaleDetail, string, string>? ViewFranchiseRequested;

    /// <summary>Raised so the view can open the receive-payment window for a credit franchise bill.</summary>
    public event Action<SaleSettlementViewModel>? ReceivePaymentRequested;

    /// <summary>Money-in on franchise credit belongs to head office (the seller), not the buying store.</summary>
    public bool CanReceivePayment => IsSuperAdmin;

    /// <summary>A branch's old balance is entered by head office only.</summary>
    public bool CanEditOldBalance => Permissions.IsCentralUser && Permissions.CanUpdate(AppModules.FranchiseSales);

    /// <summary>Set by the view: shows the old-balance dialog for a branch (name, current value); null result = cancelled.</summary>
    public Func<string, FranchiseOpeningBalance, FranchiseOpeningBalance?>? EditOpeningBalance { get; set; }

    /// <summary>Raised to print the warehouse SALE copy (head office only).</summary>
    public event Action<SalesPrintData>? PrintSaleRequested;

    /// <summary>Raised to print/download the store PURCHASE copy.</summary>
    public event Action<PurchasePrintData>? PrintPurchaseRequested;

    /// <summary>
    /// Only head office (warehouse / central / super admin) may print the SALE copy. A scoped
    /// store user is limited to their own PURCHASE copy — they never see the
    /// warehouse's sell-side document.
    /// </summary>
    public bool CanPrintSaleCopy => Permissions.IsCentralUser;

    public FranchiseReportViewModel(
        IFranchiseSalesService franchise,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _franchise = franchise;
        _cashBank = cashBank;
        _statementExporter = exporter;
        _statementAuth = auth;
        // Bottom pane of the Branch Accounts tab lists every payment of the selected branch (lazy, cached per branch).
        Accounts.UsePayments(new GroupPaymentsState(FetchBranchPaymentsAsync));
    }

    /// <summary>All payments of one branch for the report's financial year (same call as the Receive dialog).</summary>
    private async Task<IReadOnlyList<FranchiseBranchPayment>> FetchBranchPaymentsAsync(string storeId)
    {
        var detail = await _franchise.GetBranchAccountAsync(storeId, SelectedFinancialYear?.Id);
        return detail.Payments;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> FranchiseColumns = ExportColumnBuilder.For<FranchiseSaleListItem>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Date", r => r.BillDate)
        .Text("Franchise / Store (Buyer)", r => r.FranchiseName)
        .Text("Type", r => r.BillType)
        .Text("Payment", r => r.PaymentMethod)
        .Text("Status", r => r.Status)
        .Currency("Grand Total", r => r.GrandTotal, ExportTotal.Sum)
        .Currency("Paid", r => r.Paid, ExportTotal.Sum)
        .Currency("Due", r => r.Due, ExportTotal.Sum)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> BranchAccountColumns = ExportColumnBuilder.For<FranchiseBranchAccount>()
        .Text("Branch", r => r.StoreName)
        .Currency("Old Balance", r => r.OldBalance, ExportTotal.Sum)
        .Integer("Bills", r => r.Bills, ExportTotal.Sum)
        .Currency("Sales", r => r.Sales, ExportTotal.Sum)
        .Currency("Received", r => r.Received, ExportTotal.Sum)
        .Currency("Cash Received", r => r.CashReceived, ExportTotal.Sum)
        .Currency("Bank Received", r => r.BankReceived, ExportTotal.Sum)
        .Currency("UPI Received", r => r.UpiReceived, ExportTotal.Sum)
        .Currency("Outstanding", r => r.Outstanding, ExportTotal.Sum)
        .DateTime("Last Bill", r => r.LastBillDate)
        .DateTime("Last Payment", r => r.LastPaymentDate)
        .Build();

    // The export follows the active tab: Bills -> bill rows, Branch Accounts -> one row per branch.
    public override string ExportTitle => ShowBranchAccounts ? BranchAccountsExportTitle : "Franchise Sales Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ShowBranchAccounts ? BranchAccountColumns : FranchiseColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        if (ShowBranchAccounts)
        {
            // The accounts report is unpaged: every branch comes back in one response.
            var accounts = await _franchise.GetAccountsAsync(query);
            return new ExportPage(accounts.Branches.Cast<object>().ToList(), accounts.Branches.Count);
        }

        var paged = await _franchise.GetReportAsync(query);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    protected override async Task LoadAsync()
    {
        if (_warehouseName == "Warehouse (Central)")
        {
            try
            {
                var wh = await _franchise.GetWarehouseAsync();
                if (wh != null && !string.IsNullOrWhiteSpace(wh.Name)) _warehouseName = wh.Name;
            }
            catch { /* keep default label */ }
        }

        var query = BuildQuery();
        var paged = await _franchise.GetReportAsync(query);
        Rows.Clear();
        foreach (var f in paged.Items) Rows.Add(f);
        ApplyPaging(paged);
        ResultTotal = Rows.Sum(r => r.GrandTotal);

        // Header stats span the whole filtered set (not just this page).
        Summary = await _franchise.GetSummaryAsync(query);

        await LoadAccountsAsync(query);
    }

    /// <summary>
    /// Loads the per-branch accounts alongside the bills. A failure here must never break the
    /// bills list, so it is reported inline on the accounts tab instead of via the error popup.
    /// </summary>
    private async Task LoadAccountsAsync(ReportQuery query)
    {
        try
        {
            var report = await _franchise.GetAccountsAsync(query);
            Accounts.Apply(report.Totals, report.Branches);
        }
        catch (Exception ex)
        {
            Accounts.Fail($"Branch accounts could not be loaded: {ex.Message}");
        }
        OnPropertyChanged(nameof(HeaderSummary));
        OnPropertyChanged(nameof(ShowOldBalanceNote));
    }

    [RelayCommand]
    private void ShowBillsTab() => ShowBranchAccounts = false;

    [RelayCommand]
    private void ShowBranchAccountsTab() => ShowBranchAccounts = true;

    // Lazily load the payments of the newly selected bill; a newer selection cancels the older load.
    partial void OnSelectedRowChanged(FranchiseSaleListItem? value) => _ = Payments.LoadAsync(value?.Id, _franchise.GetDetailAsync);

    /// <summary>View a bill: the row whose button was clicked, or (Enter / double-click) the selected row.</summary>
    [RelayCommand]
    private async Task ViewSelectedAsync(FranchiseSaleListItem? row)
    {
        row ??= SelectedRow;
        if (row == null || string.IsNullOrEmpty(row.Id)) return;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _franchise.GetDetailAsync(row.Id);
            if (detail == null) { SetError("Franchise sale not found."); return; }
            ViewFranchiseRequested?.Invoke(detail, _warehouseName, ResolveStoreName(detail, row));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>Receive a payment (split across accounts if needed) against a credit bill (the clicked row, else the selection).</summary>
    [RelayCommand]
    private async Task ReceivePaymentAsync(FranchiseSaleListItem? row)
    {
        if (!CanReceivePayment) return;
        var detail = await LoadDetailAsync(row ?? SelectedRow);
        if (detail == null) return;
        if (!detail.HasPendingDue)
        {
            DialogService.Info("This bill has no outstanding balance.", "Receive Payment");
            return;
        }

        // Franchise money lands in the warehouse's (business-level) Cash & Bank accounts.
        var settlement = new SaleSettlementViewModel(
            async req =>
            {
                var r = await _franchise.SettleAsync(detail.Id, req);
                return (r.Success, r.Message);
            },
            _cashBank, detail,
            accountStoreId: null,
            accountFilter: a => string.IsNullOrEmpty(a.ScopeStoreId));
        ReceivePaymentRequested?.Invoke(settlement);
    }

    /// <summary>Print the warehouse SALE copy of a bill (head office only; the clicked row, else the selection).</summary>
    [RelayCommand]
    private async Task PrintSaleCopyAsync(FranchiseSaleListItem? row)
    {
        // Guard: a scoped store user must never reach the warehouse sell-side copy.
        if (!CanPrintSaleCopy) return;
        row ??= SelectedRow;
        var detail = await LoadDetailAsync(row);
        if (detail == null) return;
        PrintSaleRequested?.Invoke(
            FranchisePrintFactory.BuildSalePrint(detail, _warehouseName, ResolveStoreName(detail, row)));
    }

    /// <summary>Print / download the store PURCHASE copy of a bill (the clicked row, else the selection).</summary>
    [RelayCommand]
    private async Task PrintPurchaseCopyAsync(FranchiseSaleListItem? row)
    {
        row ??= SelectedRow;
        var detail = await LoadDetailAsync(row);
        if (detail == null) return;
        PrintPurchaseRequested?.Invoke(
            FranchisePrintFactory.BuildPurchasePrint(detail, _warehouseName, ResolveStoreName(detail, row)));
    }

    /// <summary>Fetch the full bill of <paramref name="row"/>; null if nothing usable.</summary>
    private async Task<SaleDetail?> LoadDetailAsync(FranchiseSaleListItem? row)
    {
        if (row == null || string.IsNullOrEmpty(row.Id)) return null;
        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await _franchise.GetDetailAsync(row.Id);
            if (detail == null) SetError("Franchise sale not found.");
            return detail;
        }
        catch (Exception ex) { SetError(ex.Message); return null; }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    private string ResolveStoreName(SaleDetail detail, FranchiseSaleListItem? row) =>
        StoreNames.TryGetValue(detail.StoreId, out var n)
            ? n
            : (string.IsNullOrWhiteSpace(row?.FranchiseName) ? "—" : row!.FranchiseName);

    // ── Branch Accounts: receive from a branch ──────────────────

    /// <summary>Raised so the view can open the "Receive from branch" dialog.</summary>
    public event Action<BranchReceiveViewModel>? ReceiveBranchRequested;

    /// <summary>
    /// Receive ONE payment from a branch (row button on the Branch Accounts tab). The dialog lists the branch's
    /// outstanding dues + payment history; the server applies the amount to the oldest dues first. A branch with
    /// nothing outstanding is offered the old-balance entry first.
    /// </summary>
    [RelayCommand]
    private async Task ReceiveBranchAsync(FranchiseBranchAccount? branch)
    {
        branch ??= Accounts.Selected;
        if (!CanReceivePayment || branch == null) return;
        await RunExclusiveAsync(async () =>
        {
            if (!branch.HasOutstanding)
            {
                if (!CanEditOldBalance)
                {
                    DialogService.Info("This branch has no outstanding balance.", ReceiveTitle);
                    return;
                }
                if (!DialogService.Confirm(EnterOldBalancePrompt, ReceiveTitle)) return;
                if (!await EnterOldBalanceAsync(branch)) return;
            }
            ReceiveBranchRequested?.Invoke(new BranchReceiveViewModel(_franchise, _cashBank, branch, SelectedFinancialYear?.Id));
        });
    }

    // ── Branch Accounts: old balance ────────────────────────────

    /// <summary>Enter or edit the old balance of a branch (the clicked row, else the selected branch).</summary>
    [RelayCommand]
    private async Task EditBranchOldBalanceAsync(FranchiseBranchAccount? branch)
    {
        branch ??= Accounts.Selected;
        if (!CanEditOldBalance || branch == null) return;
        await RunExclusiveAsync(() => EnterOldBalanceAsync(branch));
    }

    /// <summary>
    /// Old-balance dialog, save, then refresh the report. True when the saved balance still has money to collect
    /// (false when cancelled, failed, fully received or an advance).
    /// </summary>
    private async Task<bool> EnterOldBalanceAsync(FranchiseBranchAccount branch)
    {
        if (EditOpeningBalance == null) return false;
        try
        {
            var current = await _franchise.GetOpeningBalanceAsync(branch.StoreId);
            var edited = EditOpeningBalance(branch.StoreName, current);
            if (edited == null) return false;
            await _franchise.SaveOpeningBalanceAsync(branch.StoreId, edited);
            await RefreshAsync();
            return edited.Amount > current.Received;
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            return false;
        }
    }

    // ── Branch Accounts: statement (ledger) ─────────────────────

    /// <summary>Raised so the view can open the branch statement window.</summary>
    public event Action<BranchStatementViewModel>? BranchStatementRequested;

    /// <summary>Open the detailed statement of a branch (the clicked row, else the selected branch).</summary>
    [RelayCommand]
    private void ViewBranchStatement(FranchiseBranchAccount? branch)
    {
        branch ??= Accounts.Selected;
        if (branch == null) return;
        var statement = new BranchStatementViewModel(
            _franchise, _statementExporter, Permissions, _statementAuth, branch, SelectedFinancialYear?.Id);
        statement.OldBalanceSaved += () => _ = RefreshAsync();
        BranchStatementRequested?.Invoke(statement);
    }
}
