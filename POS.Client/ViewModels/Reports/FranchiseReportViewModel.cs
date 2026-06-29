using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Franchise Sale List report. Lists warehouse → store franchise sales for the
/// chosen financial year, with read-only view and (permission-gated) cancel.
/// The store filter here selects the buyer franchise/store.
/// </summary>
public partial class FranchiseReportViewModel : ReportListViewModel
{
    private readonly IFranchiseSalesService _franchise;
    private string _warehouseName = "Warehouse (Central)";

    public ObservableCollection<FranchiseSaleListItem> Rows { get; } = new();
    [ObservableProperty] private FranchiseSaleListItem? _selectedRow;

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Raised so the view can open the read-only franchise-sale viewer.</summary>
    public event Action<SaleDetail, string, string>? ViewFranchiseRequested;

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

        var paged = await _franchise.GetReportAsync(BuildQuery());
        Rows.Clear();
        foreach (var f in paged.Items) Rows.Add(f);
        ApplyPaging(paged);
        ResultTotal = Rows.Sum(r => r.GrandTotal);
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
            var storeName = StoreNames.TryGetValue(detail.StoreId, out var n)
                ? n
                : (string.IsNullOrWhiteSpace(SelectedRow.FranchiseName) ? "—" : SelectedRow.FranchiseName);
            ViewFranchiseRequested?.Invoke(detail, _warehouseName, storeName);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    [RelayCommand]
    private async Task CancelSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        if (string.Equals(SelectedRow.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("This franchise sale is already cancelled.", "Cancel Franchise Sale", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Cancel franchise sale {SelectedRow.BillNo}? Stock returns to the warehouse and is removed from the store. This cannot be undone.",
            "Cancel Franchise Sale", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling…");
        try
        {
            var result = await _franchise.CancelAsync(SelectedRow.Id);
            if (result.Success) { SetBusy(false, string.Empty); await RefreshAsync(); }
            else SetError(result.Message);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }
}
