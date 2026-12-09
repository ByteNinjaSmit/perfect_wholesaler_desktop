using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Helpers.BillDetail;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Billing;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Warehouse Sale List report (Reports menu, central users only): every warehouse bill of the chosen financial
/// year with Paid / Due, a Customer Accounts tab (sales / received / outstanding per customer with the account
/// split), the per-bill money history, Receive Payment against credit bills, bill copy printing and export.
/// Built on <see cref="ReportListViewModel"/>; the stats strip, payments strip, accounts panel and tab strip are
/// the same shared pieces the Franchise Sale List uses.
/// </summary>
public partial class WarehouseSaleReportViewModel : ReportListViewModel
{
    private readonly IWarehouseSalesService _api;
    private readonly ICashBankService _cashBank;
    private string _warehouseName = WarehouseReportConstants.DefaultWarehouseName;
    private bool _warehouseNameLoaded;

    public ObservableCollection<SaleInvoice> Rows { get; } = new();
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendWhatsAppCommand), nameof(CancelBillCommand))]
    private SaleInvoice? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters.</summary>
    [ObservableProperty] private SalesReportSummary _summary = new();

    /// <summary>False = "Bills" grid, true = "Customer Accounts" grid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBills), nameof(ExportTitle), nameof(ExportColumns))]
    private bool _showCustomerAccounts;

    public bool ShowBills => !ShowCustomerAccounts;

    /// <summary>Customer accounts: rows, grand totals (cash / bank / UPI feed the stats strip), selection, inline error.</summary>
    public BillAccountsState<WarehouseCustomerAccount> Accounts { get; } = new();

    /// <summary>Money history of the selected bill (lazy-loaded; a newer selection cancels the older load).</summary>
    public BillPaymentLegsState Payments { get; } = new();

    protected override string ModuleKey => AppModules.WarehouseSales;

    // ── Filter bar configuration ────────────────────────────────
    public override bool ShowPaymentStatusFilter => true;
    public override bool ShowPaymentMethodFilter => false;   // the warehouse list has no payment-method filter
    public override bool ShowDatePresets => true;
    protected override bool UsesStoreFilter => false;        // head-office report: never store-scoped
    protected override string FixedScopeLabel => _warehouseName;
    public override string ScopeBadgeCaption => WarehouseReportConstants.ScopeCaption;

    // ── Permissions (central-user gate lives in the permission service) ──
    /// <summary>Receive Payment needs UPDATE on the warehouse module (and a central user / super admin).</summary>
    public bool CanReceivePayment => Permissions.CanUseWarehouseModule(ModuleKey, PermissionAction.Update);

    /// <summary>WhatsApp resend rides on UPDATE (same right as receiving a payment).</summary>
    public bool CanWhatsApp => CanReceivePayment;

    /// <summary>Cancelling a bill needs DELETE on the warehouse module (manager / super admin; the Operator preset has none).</summary>
    public bool CanCancelBill => Permissions.CanUseWarehouseModule(ModuleKey, PermissionAction.Delete);

    // ── Events the view turns into windows ──────────────────────
    /// <summary>Raised so the view can open the read-only bill viewer.</summary>
    public event Action<BillDetailDocument>? ViewBillRequested;

    /// <summary>Raised so the view can open the receive-payment window.</summary>
    public event Action<SaleSettlementViewModel>? ReceivePaymentRequested;

    /// <summary>Raised to print / download the bill copy (80mm thermal / A5 / PDF fallback decided by the print window).</summary>
    public event Action<SalesPrintData>? PrintSaleRequested;

    public WarehouseSaleReportViewModel(
        IWarehouseSalesService api,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _api = api;
        _cashBank = cashBank;
    }

    // ── Export (Excel / PDF) ────────────────────────────────────
    private static readonly IReadOnlyList<ExportColumn> BillColumns = ExportColumnBuilder.For<SaleInvoice>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Date", r => r.BillDate)
        .Text("Customer", r => r.CustomerNameDisplay)
        .Text("Mobile", r => r.CustomerMobile)
        .Text("Type", r => r.BillType)
        .Text("Payment", r => r.PaymentDisplay)
        .Text("Status", r => r.Status)
        .Currency("Taxable", r => SaleInvoice.CountedAmount(r, r.TaxableAmount), ExportTotal.Sum)
        .Currency("GST", r => SaleInvoice.CountedAmount(r, r.GstAmount), ExportTotal.Sum)
        .Currency("Grand Total", r => SaleInvoice.CountedAmount(r, r.GrandTotal), ExportTotal.Sum)
        .Currency("Paid", r => SaleInvoice.CountedAmount(r, r.PaidAmount), ExportTotal.Sum)
        .Currency("Due", r => SaleInvoice.CountedAmount(r, r.AmountDue), ExportTotal.Sum)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> CustomerAccountColumns = ExportColumnBuilder.For<WarehouseCustomerAccount>()
        .Text("Customer", r => r.DisplayName)
        .Text("Mobile / Key", r => r.GroupId)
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

    // The export follows the active tab: Bills -> bill rows, Customer Accounts -> one row per customer.
    public override string ExportTitle => ShowCustomerAccounts
        ? WarehouseReportConstants.CustomerAccountsExportTitle
        : WarehouseReportConstants.BillsExportTitle;

    public override IReadOnlyList<ExportColumn> ExportColumns => ShowCustomerAccounts ? CustomerAccountColumns : BillColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        if (ShowCustomerAccounts)
        {
            // The accounts report is unpaged: every customer comes back in one response.
            var accounts = await _api.GetAccountsAsync(query);
            return new ExportPage(accounts.Groups.Cast<object>().ToList(), accounts.Groups.Count);
        }

        var paged = await _api.GetReportAsync(query);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    // ── Loading ─────────────────────────────────────────────────
    protected override async Task LoadAsync()
    {
        await EnsureWarehouseNameAsync();

        var query = BuildQuery();
        var paged = await _api.GetReportAsync(query);
        Rows.Clear();
        foreach (var bill in paged.Items) Rows.Add(bill);
        ApplyPaging(paged);
        ResultTotal = Rows.Where(r => r.CountsTowardTotals).Sum(r => r.GrandTotal);

        // Header stats span the whole filtered set (not just this page).
        Summary = await _api.GetSummaryAsync(query);

        await LoadAccountsAsync(query);
    }

    private async Task EnsureWarehouseNameAsync()
    {
        if (_warehouseNameLoaded) return;
        try
        {
            var context = await _api.GetContextAsync();
            var name = context?.Warehouse?.Name;
            if (!string.IsNullOrWhiteSpace(name)) _warehouseName = name;
            _warehouseNameLoaded = true;
        }
        catch { /* keep the default label; retried on the next load */ }
        LockedStoreName = _warehouseName;
    }

    /// <summary>A failure here must never break the bills list: it is reported inline on the accounts tab.</summary>
    private async Task LoadAccountsAsync(ReportQuery query)
    {
        try
        {
            var report = await _api.GetAccountsAsync(query);
            Accounts.Apply(report.Totals, report.Groups);
        }
        catch (Exception ex)
        {
            Accounts.Fail(WarehouseReportConstants.AccountsLoadFailedPrefix + ex.Message);
        }
    }

    [RelayCommand]
    private void ShowBillsTab() => ShowCustomerAccounts = false;

    [RelayCommand]
    private void ShowCustomerAccountsTab() => ShowCustomerAccounts = true;

    // Lazily load the money history of the newly selected bill; a newer selection cancels the older load.
    partial void OnSelectedRowChanged(SaleInvoice? value) => _ = Payments.LoadAsync(value?.Id, _api.GetDetailAsync);

    // ── Bill actions ────────────────────────────────────────────
    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        var detail = await LoadSelectedDetailAsync(WarehouseReportConstants.LoadingBill);
        if (detail == null) return;
        ViewBillRequested?.Invoke(SaleBillDetailMapper.From(detail, _warehouseName));
    }

    /// <summary>
    /// Print one labelled copy (TAX INVOICE, firm = warehouse name) of the selected bill. The parameter picks the
    /// copy (<see cref="PrintCopyLabels"/>, or <see cref="PrintCopySelection.Both"/> for customer + office).
    /// </summary>
    [RelayCommand]
    private async Task PrintCopyAsync(string? copy)
    {
        var detail = await LoadSelectedDetailAsync(WarehouseReportConstants.PreparingPrint);
        if (detail == null) return;
        foreach (var label in PrintCopySelection.LabelsFor(copy))
        {
            var data = SaleReceiptBuilder.FromDetail(detail, _warehouseName);
            data.CopyLabel = label;
            PrintSaleRequested?.Invoke(data);
        }
    }

    /// <summary>Opens the print window for a bill (used by Receive ▸ F3 Save &amp; Print, after the payment is posted).</summary>
    public async Task PrintSaleAsync(string saleId)
    {
        try
        {
            var detail = await _api.GetDetailAsync(saleId);
            if (detail != null) PrintSaleRequested?.Invoke(SaleReceiptBuilder.FromDetail(detail, _warehouseName));
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    /// <summary>Resend the selected bill's receipt PDF to the customer's WhatsApp (after confirming the number).</summary>
    [RelayCommand(CanExecute = nameof(CanSendWhatsAppSelected))]
    private async Task SendWhatsAppAsync()
    {
        var bill = SelectedRow;
        if (bill == null || !WarehouseBillRules.CanSendWhatsApp(bill, CanWhatsApp)) return;

        var mobile = IndianFormats.NormalizeMobile(bill.CustomerMobile);
        if (!DialogService.Confirm(WarehouseReportConstants.WhatsAppConfirm(bill.BillNo, mobile), WarehouseReportConstants.WhatsAppTitle))
            return;

        SetBusy(true, WarehouseReportConstants.SendingWhatsApp);
        try
        {
            var result = await _api.ResendWhatsAppReceiptAsync(bill.Id);
            if (result.Sent) DialogService.Info(result.Message, WarehouseReportConstants.WhatsAppTitle);
            else DialogService.Warning(result.Message, WarehouseReportConstants.WhatsAppTitle);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private bool CanSendWhatsAppSelected() => WarehouseBillRules.CanSendWhatsApp(SelectedRow, CanWhatsApp);

    /// <summary>Cancel the selected unpaid bill (reverses stock + ledger). Paid / part-paid bills need a Sale Return.</summary>
    [RelayCommand(CanExecute = nameof(CanCancelSelected))]
    private async Task CancelBillAsync()
    {
        var bill = SelectedRow;
        if (bill == null || !CanCancelBill) return;
        if (WarehouseBillRules.HasPayment(bill))
        {
            DialogService.Info(WarehouseReportConstants.CancelNeedsReturnMessage, WarehouseReportConstants.CancelTitle);
            return;
        }
        if (!DialogService.Confirm(WarehouseReportConstants.CancelConfirm(bill.BillNo), WarehouseReportConstants.CancelTitle))
            return;

        SetBusy(true, WarehouseReportConstants.CancellingBill);
        try
        {
            var result = await _api.CancelAsync(bill.Id);
            if (!result.Success)
            {
                SetError(result.Message);
                return;
            }
        }
        catch (Exception ex) { SetError(ex.Message); return; }
        finally { SetBusy(false, string.Empty); }

        DialogService.Info(WarehouseReportConstants.BillCancelled(bill.BillNo), WarehouseReportConstants.CancelTitle);
        await RefreshAsync();
    }

    private bool CanCancelSelected() => WarehouseBillRules.CanCancel(SelectedRow, CanCancelBill);

    /// <summary>Button / Ctrl+R: Bills tab receives against the selected bill, Customer Accounts tab against the customer's oldest unpaid bill.</summary>
    [RelayCommand]
    private Task ReceiveFromActiveTabAsync() => ShowCustomerAccounts ? ReceiveForCustomerAsync() : ReceivePaymentAsync();

    /// <summary>Receive a payment (split across company accounts if needed) against the selected credit bill.</summary>
    private async Task ReceivePaymentAsync()
    {
        if (!CanReceivePayment) return;
        if (SelectedRow == null)
        {
            DialogService.Info(WarehouseReportConstants.SelectBillMessage, WarehouseReportConstants.ReceiveTitle);
            return;
        }
        var detail = await LoadSelectedDetailAsync(WarehouseReportConstants.LoadingBill);
        if (detail != null) RequestSettlement(detail);
    }

    /// <summary>Customer Accounts tab: receive against the selected customer's oldest unpaid bill.</summary>
    private async Task ReceiveForCustomerAsync()
    {
        if (!CanReceivePayment) return;
        var group = Accounts.Selected;
        if (group == null)
        {
            DialogService.Info(WarehouseReportConstants.SelectCustomerMessage, WarehouseReportConstants.ReceiveTitle);
            return;
        }

        SetBusy(true, WarehouseReportConstants.FindingCustomerBills);
        SaleDetail? detail;
        try
        {
            var query = BuildQuery();
            query.From = null;                       // the financial year header already bounds the lookup
            query.To = null;
            query.Search = WarehouseCustomerBills.SearchTerm(group);
            query.Status = WarehouseReportConstants.ConfirmedStatus;
            query.BillType = WarehouseReportConstants.InvoiceBillType;
            query.PaymentStatus = WarehouseReportConstants.PendingPaymentStatus;
            query.PageSize = WarehouseReportConstants.CustomerBillLookupLimit;

            var oldest = await WarehouseCustomerBills.FindOldestUnpaidAsync(page =>
            {
                query.Page = page;
                return _api.GetReportAsync(query);
            }, group);
            if (oldest == null)
            {
                DialogService.Info(WarehouseReportConstants.NoCustomerDueMessage, WarehouseReportConstants.ReceiveTitle);
                return;
            }
            detail = await _api.GetDetailAsync(oldest.Id);
        }
        catch (Exception ex) { SetError(ex.Message); return; }
        finally { SetBusy(false, string.Empty); }

        if (detail == null) { SetError(WarehouseReportConstants.BillNotFoundMessage); return; }
        RequestSettlement(detail);
    }

    private void RequestSettlement(SaleDetail detail)
    {
        if (!detail.HasPendingDue)
        {
            DialogService.Info(WarehouseReportConstants.NoOutstandingMessage, WarehouseReportConstants.ReceiveTitle);
            return;
        }
        ReceivePaymentRequested?.Invoke(CreateSettlement(detail));
    }

    /// <summary>
    /// Settlement of a warehouse bill: posts to <c>warehouse-sales/{id}/settle</c> and may land only in company-level
    /// Cash &amp; Bank accounts (warehouse money never goes into a store drawer).
    /// </summary>
    public SaleSettlementViewModel CreateSettlement(SaleDetail detail) =>
        new(async request =>
            {
                var response = await _api.SettleAsync(detail.Id, request);
                return (response.Success, response.Message);
            },
            _cashBank, detail,
            accountStoreId: null,
            accountFilter: SaleBillingProfile.IsCompanyAccount)
        { PrintEnabled = true };

    /// <summary>Fetch the full bill for the current selection; null (and an error) when nothing usable.</summary>
    private async Task<SaleDetail?> LoadSelectedDetailAsync(string busyMessage)
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return null;
        SetBusy(true, busyMessage);
        try
        {
            var detail = await _api.GetDetailAsync(SelectedRow.Id);
            if (detail == null) SetError(WarehouseReportConstants.BillNotFoundMessage);
            return detail;
        }
        catch (Exception ex) { SetError(ex.Message); return null; }
        finally { SetBusy(false, string.Empty); }
    }
}
