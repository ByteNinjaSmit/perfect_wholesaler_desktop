using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Sales List (All) report. Lists every sale invoice/estimate for the chosen
/// financial year, filtered by date, store scope, status, type and payment, with
/// read-only view and (permission-gated) cancel actions.
/// </summary>
public partial class SalesReportViewModel : ReportListViewModel
{
    private readonly ISalesService _sales;

    public ObservableCollection<SaleInvoice> Rows { get; } = new();
    [ObservableProperty] private SaleInvoice? _selectedRow;

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Raised so the view can open the read-only sale viewer.</summary>
    public event Action<SaleDetail>? ViewSaleRequested;

    public SalesReportViewModel(
        ISalesService sales,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _sales = sales;
    }

    protected override async Task LoadAsync()
    {
        var paged = await _sales.GetReportAsync(BuildQuery());
        Rows.Clear();
        foreach (var s in paged.Items)
        {
            s.StoreDisplayName = ResolveStoreName(s.StoreId);
            Rows.Add(s);
        }
        ApplyPaging(paged);
        ResultTotal = Rows.Sum(r => r.GrandTotal);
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
    private async Task CancelSelectedAsync()
    {
        if (SelectedRow == null || string.IsNullOrEmpty(SelectedRow.Id)) return;
        if (string.Equals(SelectedRow.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("This sale is already cancelled.", "Cancel Sale", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Cancel sale bill {SelectedRow.BillNo}? Stock is returned and the bill is reversed. This cannot be undone.",
            "Cancel Sale", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling…");
        try
        {
            var result = await _sales.CancelAsync(SelectedRow.Id);
            if (result.Success) { SetBusy(false, string.Empty); await RefreshAsync(); }
            else SetError(result.Message);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }
}
