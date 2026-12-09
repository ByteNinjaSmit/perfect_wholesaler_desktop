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
    private string _warehouseName = "Warehouse (Central)";

    public ObservableCollection<FranchiseSaleListItem> Rows { get; } = new();
    [ObservableProperty] private FranchiseSaleListItem? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty] private SalesReportSummary _summary = new();

    // ── Branch Accounts tab ─────────────────────────────────────
    private const string SelectBillHint = "Select a bill to see its payments.";
    private const string LoadingPaymentsHint = "Loading payments…";
    private const string NoPaymentsMessage = "No payment received (full credit)";
    private const string BranchAccountsExportTitle = "Franchise Branch Accounts";

    /// <summary>False = "Bills" grid, true = "Branch Accounts" grid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBills), nameof(ExportTitle), nameof(ExportColumns))]
    private bool _showBranchAccounts;

    public bool ShowBills => !ShowBranchAccounts;

    public ObservableCollection<FranchiseBranchAccount> BranchAccounts { get; } = new();

    /// <summary>Grand totals of the accounts report (cash / bank / UPI received feed the stats strip).</summary>
    [ObservableProperty] private FranchiseAccountTotals _accountTotals = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedBranch), nameof(SelectedBranchHasReceipts), nameof(SelectedBranchHasNoReceipts))]
    private FranchiseBranchAccount? _selectedBranch;

    public bool HasSelectedBranch => SelectedBranch != null;
    public bool SelectedBranchHasReceipts => SelectedBranch?.HasReceipts == true;
    public bool SelectedBranchHasNoReceipts => SelectedBranch != null && !SelectedBranch.HasReceipts;

    /// <summary>Non-empty when the accounts call failed; shown inline (the bills list is unaffected).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccountsError))]
    private string _accountsError = string.Empty;

    public bool HasAccountsError => !string.IsNullOrEmpty(AccountsError);

    /// <summary>True when the accounts call succeeded but no branch matched the filters.</summary>
    public bool ShowNoBranches => BranchAccounts.Count == 0 && !HasAccountsError;

    // ── Selected-bill payments strip ────────────────────────────
    public ObservableCollection<FranchisePaymentLeg> SelectedBillLegs { get; } = new();
    [ObservableProperty] private bool _isLoadingLegs;
    [ObservableProperty] private string _legsMessage = SelectBillHint;
    private CancellationTokenSource? _legsCts;

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Raised so the view can open the read-only franchise-sale viewer.</summary>
    public event Action<SaleDetail, string, string>? ViewFranchiseRequested;

    /// <summary>Raised so the view can open the receive-payment window for a credit franchise bill.</summary>
    public event Action<SaleSettlementViewModel>? ReceivePaymentRequested;

    /// <summary>Money-in on franchise credit belongs to head office (the seller), not the buying store.</summary>
    public bool CanReceivePayment => IsSuperAdmin;

    /// <summary>Raised to print the warehouse SALE copy (super admin only).</summary>
    public event Action<SalesPrintData>? PrintSaleRequested;

    /// <summary>Raised to print/download the store PURCHASE copy.</summary>
    public event Action<PurchasePrintData>? PrintPurchaseRequested;

    /// <summary>
    /// Only the warehouse/super admin may print the SALE (warehouse) copy. A scoped
    /// store user is limited to their own PURCHASE copy — they never see the
    /// warehouse's sell-side document.
    /// </summary>
    public bool CanPrintSaleCopy => IsSuperAdmin;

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
        var previousStoreId = SelectedBranch?.StoreId;
        try
        {
            var report = await _franchise.GetAccountsAsync(query);
            AccountsError = string.Empty;
            AccountTotals = report.Totals;
            BranchAccounts.Clear();
            foreach (var branch in report.Branches) BranchAccounts.Add(branch);
        }
        catch (Exception ex)
        {
            AccountsError = $"Branch accounts could not be loaded: {ex.Message}";
            AccountTotals = new FranchiseAccountTotals();
            BranchAccounts.Clear();
        }

        SelectedBranch = previousStoreId == null
            ? null
            : BranchAccounts.FirstOrDefault(b => b.StoreId == previousStoreId);
        OnPropertyChanged(nameof(ShowNoBranches));
    }

    [RelayCommand]
    private void ShowBillsTab() => ShowBranchAccounts = false;

    [RelayCommand]
    private void ShowBranchAccountsTab() => ShowBranchAccounts = true;

    // Lazily load the payments of the newly selected bill; a newer selection cancels the older load.
    partial void OnSelectedRowChanged(FranchiseSaleListItem? value) => _ = LoadSelectedBillLegsAsync(value);

    private async Task LoadSelectedBillLegsAsync(FranchiseSaleListItem? row)
    {
        _legsCts?.Cancel();
        var cts = _legsCts = new CancellationTokenSource();
        var token = cts.Token;

        SelectedBillLegs.Clear();
        if (row == null || string.IsNullOrEmpty(row.Id))
        {
            IsLoadingLegs = false;
            LegsMessage = SelectBillHint;
            return;
        }

        IsLoadingLegs = true;
        LegsMessage = LoadingPaymentsHint;
        try
        {
            var detail = await _franchise.GetDetailAsync(row.Id);
            if (token.IsCancellationRequested) return;

            foreach (var leg in detail?.PaymentLegs ?? new List<FranchisePaymentLeg>())
                SelectedBillLegs.Add(leg);
            LegsMessage = SelectedBillLegs.Count == 0 ? NoPaymentsMessage : string.Empty;
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) LegsMessage = $"Could not load payments: {ex.Message}";
        }
        finally
        {
            if (!token.IsCancellationRequested) IsLoadingLegs = false;
        }
    }

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _franchise.GetDetailAsync(SelectedRow.Id);
            if (detail == null) { SetError("Franchise sale not found."); return; }
            ViewFranchiseRequested?.Invoke(detail, _warehouseName, ResolveStoreName(detail));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    /// <summary>Receive a payment (split across accounts if needed) against the selected credit bill.</summary>
    [RelayCommand]
    private async Task ReceivePaymentAsync()
    {
        if (!CanReceivePayment) return;
        var detail = await LoadSelectedDetailAsync();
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

    /// <summary>Print the warehouse SALE copy of the selected bill (super admin only).</summary>
    [RelayCommand]
    private async Task PrintSaleCopyAsync()
    {
        // Guard: a scoped store user must never reach the warehouse sell-side copy.
        if (!CanPrintSaleCopy) return;
        var detail = await LoadSelectedDetailAsync();
        if (detail == null) return;
        PrintSaleRequested?.Invoke(
            FranchisePrintFactory.BuildSalePrint(detail, _warehouseName, ResolveStoreName(detail)));
    }

    /// <summary>Print / download the store PURCHASE copy of the selected bill.</summary>
    [RelayCommand]
    private async Task PrintPurchaseCopyAsync()
    {
        var detail = await LoadSelectedDetailAsync();
        if (detail == null) return;
        PrintPurchaseRequested?.Invoke(
            FranchisePrintFactory.BuildPurchasePrint(detail, _warehouseName, ResolveStoreName(detail)));
    }

    /// <summary>Fetch the full bill for the current selection; null if nothing usable.</summary>
    private async Task<SaleDetail?> LoadSelectedDetailAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return null;
        SetBusy(true, "Preparing print…");
        try
        {
            var detail = await _franchise.GetDetailAsync(SelectedRow.Id);
            if (detail == null) SetError("Franchise sale not found.");
            return detail;
        }
        catch (Exception ex) { SetError(ex.Message); return null; }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }

    private string ResolveStoreName(SaleDetail detail) =>
        StoreNames.TryGetValue(detail.StoreId, out var n)
            ? n
            : (string.IsNullOrWhiteSpace(SelectedRow?.FranchiseName) ? "—" : SelectedRow!.FranchiseName);
}
