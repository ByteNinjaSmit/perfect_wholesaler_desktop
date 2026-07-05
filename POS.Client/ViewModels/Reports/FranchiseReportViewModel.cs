using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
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
    private string _warehouseName = "Warehouse (Central)";

    public ObservableCollection<FranchiseSaleListItem> Rows { get; } = new();
    [ObservableProperty] private FranchiseSaleListItem? _selectedRow;

    /// <summary>Header stats — recomputed on every load so they track the active filters + scope.</summary>
    [ObservableProperty] private SalesReportSummary _summary = new();

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Raised so the view can open the read-only franchise-sale viewer.</summary>
    public event Action<SaleDetail, string, string>? ViewFranchiseRequested;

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
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _franchise = franchise;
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
