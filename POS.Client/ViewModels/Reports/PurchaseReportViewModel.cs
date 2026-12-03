using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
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

    public ObservableCollection<PurchaseInvoice> Rows { get; } = new();
    [ObservableProperty] private PurchaseInvoice? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty] private PurchaseReportSummary _summary = new();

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
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _purchases = purchases;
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

    public override string ExportTitle => "Purchase Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => PurchaseColumns;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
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
