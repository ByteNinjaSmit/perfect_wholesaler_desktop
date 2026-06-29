using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Models;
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

    protected override string ModuleKey => AppModules.Purchases;

    // Purchase has no estimate / payment-method list filter — keep the bar lean.
    public override bool ShowTypeFilters => false;

    /// <summary>Raised so the view can open the read-only purchase viewer.</summary>
    public event Action<PurchaseInvoice>? ViewPurchaseRequested;

    public PurchaseReportViewModel(
        IPurchaseService purchases,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _purchases = purchases;
    }

    protected override async Task LoadAsync()
    {
        var paged = await _purchases.GetReportAsync(BuildQuery());
        Rows.Clear();
        foreach (var p in paged.Items) Rows.Add(p);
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
            var detail = await _purchases.GetByIdAsync(SelectedRow.Id);
            if (detail == null) { SetError("Purchase not found."); return; }
            detail.StoreDisplayName = SelectedRow.StoreDisplayName;
            ViewPurchaseRequested?.Invoke(detail);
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
            MessageBox.Show("This purchase is already cancelled.", "Cancel Purchase", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Cancel purchase {SelectedRow.BillNo}? Warehouse stock is reversed atomically. This cannot be undone.",
            "Cancel Purchase", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        SetBusy(true, "Cancelling…");
        try
        {
            var result = await _purchases.CancelAsync(SelectedRow.Id);
            if (result.Success) { SetBusy(false, string.Empty); await RefreshAsync(); }
            else SetError(result.Message);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { if (IsBusy) SetBusy(false, string.Empty); }
    }
}
