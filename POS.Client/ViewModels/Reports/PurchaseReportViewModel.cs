using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Purchase List report. Lists purchase bills for the chosen financial year.
/// Store scope is enforced server-side from the caller's token; super admins may
/// additionally pick a store. Search matches the reference (bill) number.
/// </summary>
public partial class PurchaseReportViewModel : ReportListViewModel
{
    private readonly IPurchaseService _purchases;
    private readonly ISupplierAccountsService _suppliers;
    private readonly IPartyStatementService _statements;
    private readonly ICashBankService _cashBank;
    private readonly IAuthService _authService;

    public ObservableCollection<PurchaseInvoice> Rows { get; } = new();
    [ObservableProperty] private PurchaseInvoice? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty] private PurchaseReportSummary _summary = new();

    // ── Supplier Accounts tab ───────────────────────────────────
    private const string SupplierAccountsExportTitle = "Purchase Report - Supplier Accounts";

    /// <summary>False = "Bills" grid, true = "Supplier Accounts" grid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBills), nameof(ExportTitle), nameof(ExportColumns))]
    private bool _showSupplierAccounts;

    public bool ShowBills => !ShowSupplierAccounts;

    /// <summary>Supplier accounts: rows (Sales = purchases, Received = paid), totals, selection, inline error + payments feed.</summary>
    public BillAccountsState<SupplierAccountRow> Accounts { get; } = new();

    /// <summary>Paying a supplier settles the party ledger: same gate as the Party Statement "Pay Supplier" button.</summary>
    public bool CanPaySupplier => Permissions.CanUpdate(AppModules.Parties);

    protected override string ModuleKey => AppModules.Purchases;

    /// <summary>Reports ▸ Send on WhatsApp (shared dialog, see ReportListViewModel).</summary>
    public override string? WhatsAppShareReportType => ReportShareConstants.Purchase;

    // Purchase has no estimate / payment-method list filter — keep the bar lean.
    public override bool ShowTypeFilters => false;

    /// <summary>Raised so the view can open the read-only purchase viewer.</summary>
    public event Action<PurchaseInvoice>? ViewPurchaseRequested;

    /// <summary>Raised so the view can open the printable purchase invoice window.</summary>
    public event Action<PurchasePrintData>? PrintPurchaseRequested;

    public PurchaseReportViewModel(
        IPurchaseService purchases,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter,
        ISupplierAccountsService suppliers,
        IPartyStatementService statements,
        ICashBankService cashBank)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _purchases = purchases;
        _suppliers = suppliers;
        _statements = statements;
        _cashBank = cashBank;
        _authService = auth;
        // Bottom pane lists every payment made to the selected supplier (bills, settlements, advances); lazy, cached per supplier.
        Accounts.UsePayments(new GroupPaymentsState(async supplierId =>
            (await _suppliers.GetPaymentsAsync(supplierId, BuildQuery())).ToPayments()));
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> PurchaseColumns = ExportColumnBuilder.For<PurchaseInvoice>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Date", r => r.BillDate)
        .Text("Supplier", r => r.SupplierName)
        .Text("Store", r => r.StoreDisplayName)
        .Text("Type", r => r.BillType)
        .Text("Status", r => r.Status)
        .Currency("Taxable", r => r.TaxableAmount, ExportTotal.Sum)
        .Currency("GST", r => r.GstAmount, ExportTotal.Sum)
        .Currency("Discount", r => r.TotalDiscount, ExportTotal.Sum)
        .Currency("Grand Total", r => r.GrandTotal, ExportTotal.Sum)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> SupplierAccountColumns = ExportColumnBuilder.For<SupplierAccountRow>()
        .Text("Supplier", r => r.SupplierName)
        .Integer("Bills", r => r.Bills, ExportTotal.Sum)
        .Currency("Purchases", r => r.Sales, ExportTotal.Sum)
        .Currency("Paid", r => r.Received, ExportTotal.Sum)
        .Currency("Cash Paid", r => r.CashReceived, ExportTotal.Sum)
        .Currency("Bank Paid", r => r.BankReceived, ExportTotal.Sum)
        .Currency("UPI Paid", r => r.UpiReceived, ExportTotal.Sum)
        .Currency("Outstanding", r => r.Outstanding, ExportTotal.Sum)
        .DateTime("Last Bill", r => r.LastBillDate)
        .DateTime("Last Payment", r => r.LastPaymentDate)
        .Build();

    // The export follows the active tab: Bills -> bill rows, Supplier Accounts -> one row per supplier.
    public override string ExportTitle => ShowSupplierAccounts ? SupplierAccountsExportTitle : "Purchase Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ShowSupplierAccounts ? SupplierAccountColumns : PurchaseColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        if (ShowSupplierAccounts)
        {
            var accounts = await _suppliers.GetAccountsAsync(query);
            var rows = accounts.Suppliers.Select(SupplierAccountRow.From).Cast<object>().ToList();
            return new ExportPage(rows, rows.Count);
        }

        var paged = await _purchases.GetReportAsync(query);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var paged = await _purchases.GetReportAsync(query);
        Rows.Clear();
        foreach (var p in paged.Items) Rows.Add(p);
        ApplyPaging(paged);
        ResultTotal = Rows.Sum(r => r.GrandTotal);

        // Header stats span the whole filtered set (not just this page).
        Summary = await _purchases.GetSummaryAsync(query);

        await LoadSupplierAccountsAsync(query);
    }

    /// <summary>A failure here must never break the bills list: it is reported inline on the Supplier Accounts tab.</summary>
    private async Task LoadSupplierAccountsAsync(ReportQuery query)
    {
        try
        {
            var report = await _suppliers.GetAccountsAsync(query);
            Accounts.Apply(SupplierAccountMapper.ToTotals(report.Totals), report.Suppliers.Select(SupplierAccountRow.From));
        }
        catch (Exception ex)
        {
            Accounts.Fail($"Supplier accounts could not be loaded: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ShowBillsTab() => ShowSupplierAccounts = false;

    [RelayCommand]
    private void ShowSupplierAccountsTab() => ShowSupplierAccounts = true;

    /// <summary>Raised so the view can open the Party Statement for a supplier (supplier, period from, period to).</summary>
    public event Action<SupplierAccountRow, DateTime?, DateTime?>? SupplierStatementRequested;

    /// <summary>Raised with a ready "Pay Supplier" dialog; the view hosts it and refreshes the grid afterwards.</summary>
    public event Action<SaleSettlementViewModel>? PaySupplierRequested;

    /// <summary>View the supplier's detailed statement for the period of the report (the clicked row, else the selected one).</summary>
    [RelayCommand]
    private void ViewSupplierStatement(SupplierAccountRow? supplier)
    {
        supplier ??= Accounts.Selected;
        if (supplier == null) return;
        var query = BuildQuery();
        SupplierStatementRequested?.Invoke(supplier, query.From, query.To);
    }

    /// <summary>Pay a supplier through Cash &amp; Bank accounts: the shared settlement dialog (FIFO onto the oldest unpaid bills).</summary>
    [RelayCommand]
    private async Task PaySupplierAsync(SupplierAccountRow? supplier)
    {
        supplier ??= Accounts.Selected;
        if (supplier == null || !CanPaySupplier) return;
        if (!supplier.HasOutstanding)
        {
            DialogService.Info("This supplier has no outstanding balance.", "Pay Supplier");
            return;
        }
        SetBusy(true, "Checking outstanding…");
        try
        {
            var settlement = await PartySettlementBuilder.BuildAsync(_statements, _cashBank, _authService, supplier.SupplierId);
            SetBusy(false);
            if (settlement != null) PaySupplierRequested?.Invoke(settlement);
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _purchases.GetByIdAsync(SelectedRow.Id);
            if (detail == null) { SetError("Purchase not found."); return; }
            detail.StoreDisplayName = SelectedRow.StoreDisplayName;
            ViewPurchaseRequested?.Invoke(detail);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private async Task PrintSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Preparing print…");
        try
        {
            var full = await _purchases.GetByIdAsync(SelectedRow.Id);
            if (full == null) { SetError("Purchase not found."); return; }

            var printData = new PurchasePrintData
            {
                FirmName        = "Perfect Wholesaler",
                BillNo          = full.BillNo,
                BillDate        = full.BillDate,
                BillType        = full.BillType,
                StateType       = full.StateType,
                SupplierName    = full.SupplierName,
                SupplierAddress = full.SupplierAddress,
                SupplierMobile  = full.SupplierMobile,
                SupplierGstin   = full.SupplierGstin,
                RefBillPerson   = full.RefBillPerson,
                RefBillNo       = full.RefBillNo,
                Items           = full.Items,
                TaxableAmount   = full.TaxableAmount,
                Sgst            = full.Sgst,
                Igst            = full.Igst,
                TotalDiscount   = full.TotalDiscount,
                FreightCharges  = full.FreightCharges,
                RoundOff        = full.RoundOff,
                GrandTotal      = full.GrandTotal,
                TotalQty        = full.Items.Sum(i => i.Qty),
            };
            PrintPurchaseRequested?.Invoke(printData);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
