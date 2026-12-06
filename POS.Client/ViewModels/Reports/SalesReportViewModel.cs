using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Sales List (All) report. Lists every sale invoice/estimate for the chosen
/// financial year, filtered by date, store scope, status, type and payment, with
/// read-only view and reprint actions.
/// </summary>
public partial class SalesReportViewModel : ReportListViewModel
{
    private readonly ISalesService _sales;
    private readonly ICashBankService _cashBank;

    public ObservableCollection<SaleInvoice> Rows { get; } = new();
    [ObservableProperty] private SaleInvoice? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty] private SalesReportSummary _summary = new();

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Reports ▸ Send on WhatsApp (shared dialog, see ReportListViewModel).</summary>
    public override string? WhatsAppShareReportType => ReportShareConstants.Sales;

    /// <summary>Sales carry a receivable, so expose the payment-status (pending) filter.</summary>
    public override bool ShowPaymentStatusFilter => true;

    /// <summary>Raised so the view can open the read-only sale viewer.</summary>
    public event Action<SaleDetail>? ViewSaleRequested;

    /// <summary>Raised so the view can open the printable receipt window.</summary>
    public event Action<SalesPrintData>? PrintSaleRequested;

    public SalesReportViewModel(
        ISalesService sales,
        ICashBankService cashBank,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _sales = sales;
        _cashBank = cashBank;
    }

    /// <summary>
    /// Build the settlement view model for an outstanding credit invoice, or
    /// null when the bill has nothing to settle (fully paid / not an invoice).
    /// The receivable can only be settled here — from the reports viewer.
    /// </summary>
    public SaleSettlementViewModel? CreateSettlement(SaleDetail detail) =>
        detail.HasPendingDue ? new SaleSettlementViewModel(_sales, _cashBank, detail) : null;

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> SalesColumns = ExportColumnBuilder.For<SaleInvoice>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Date", r => r.BillDate)
        .Text("Customer", r => r.CustomerNameDisplay)
        .Text("Mobile", r => r.CustomerMobile)
        .Text("Store", r => r.StoreDisplayName)
        .Text("Type", r => r.BillType)
        .Text("Payment", r => r.PaymentDisplay)
        .Text("Status", r => r.Status)
        .Currency("Taxable", r => SaleInvoice.CountedAmount(r, r.TaxableAmount), ExportTotal.Sum)
        .Currency("GST", r => SaleInvoice.CountedAmount(r, r.GstAmount), ExportTotal.Sum)
        .Currency("Grand Total", r => SaleInvoice.CountedAmount(r, r.GrandTotal), ExportTotal.Sum)
        .Currency("Paid", r => SaleInvoice.CountedAmount(r, r.PaidAmount), ExportTotal.Sum)
        .Currency("Due", r => SaleInvoice.CountedAmount(r, r.AmountDue), ExportTotal.Sum)
        .Build();

    public override string ExportTitle => "Sales Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => SalesColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var paged = await _sales.GetReportAsync(query);
        foreach (var s in paged.Items) s.StoreDisplayName = ResolveStoreName(s.StoreId);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var paged = await _sales.GetReportAsync(query);
        Rows.Clear();
        foreach (var s in paged.Items)
        {
            s.StoreDisplayName = ResolveStoreName(s.StoreId);
            Rows.Add(s);
        }
        ApplyPaging(paged);
        ResultTotal = Rows.Where(r => r.CountsTowardTotals).Sum(r => r.GrandTotal);

        // Header stats span the whole filtered set (not just this page).
        Summary = await _sales.GetSummaryAsync(query);
    }

    private string ResolveStoreName(string storeId) =>
        string.IsNullOrWhiteSpace(storeId)
            ? "Central / Online"
            : (StoreNames.TryGetValue(storeId, out var name) ? name : "—");

    [RelayCommand]
    private async Task ViewSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        SetBusy(true, "Loading bill…");
        try
        {
            var detail = await _sales.GetDetailAsync(SelectedRow.Id);
            if (detail == null) { SetError("Sale not found."); return; }
            ViewSaleRequested?.Invoke(detail);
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
            var detail = await _sales.GetDetailAsync(SelectedRow.Id);
            if (detail == null) { SetError("Sale not found."); return; }
            var printData = SaleReceiptBuilder.FromDetail(detail, ResolveStoreName(SelectedRow.StoreId));
            PrintSaleRequested?.Invoke(printData);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }
}
