using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.BranchRequests;

namespace POS.Client.ViewModels;

/// <summary>
/// Branch Requests — stores ask the warehouse for stock.
///   Store user      → raise a request, cancel their own pending request.
///   Warehouse/admin → approve (optionally trimming quantities), reject with a reason, mark fulfilled.
/// </summary>
public partial class BranchRequestViewModel : ScopedPagedListViewModel<BranchRequest>
{
    private readonly IBranchRequestService _requests;
    private readonly IProductService _products;
    private readonly ITransferService _transfers;

    [ObservableProperty] private BusinessOpsEnums.Option? _selectedStatusFilter;

    public IReadOnlyList<BusinessOpsEnums.Option> StatusFilters => BusinessOpsEnums.RequestStatusFilterOptions;

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<BranchRequest>()
        .Text("Ref No", r => r.RefNo)
        .Date("Date", r => r.CreatedAt)
        .Text("Store", r => r.StoreName)
        .Text("Requested By", r => r.RequestedByName)
        .Text("Priority", r => r.PriorityLabel)
        .Text("Status", r => r.StatusLabel)
        .Decimal("Total Qty", r => r.TotalQty, ExportTotal.Sum)
        .Text("Items", r => r.ItemsSummary)
        .Text("Notes", r => r.Notes)
        .Build();

    public override string ExportTitle => "Branch Requests";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override IEnumerable<(string, string)> ExtraExportFilters() =>
        string.IsNullOrEmpty(SelectedStatusFilter?.Value) ? Enumerable.Empty<(string, string)>() : new[] { ("Status", SelectedStatusFilter!.Label) };

    protected override string EntityLabel => "branch requests";

    /// <summary>Only warehouse-side users (no store scope) may action requests.</summary>
    public bool CanAction => CanUpdate && IsSuperAdmin;

    public BranchRequestViewModel(
        IBranchRequestService requests, IProductService products, ITransferService transfers,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.BranchRequests, exporter)
    {
        _requests = requests;
        _products = products;
        _transfers = transfers;
        _selectedStatusFilter = StatusFilters[0];
    }

    protected override void OnScopeResolved() => OnPropertyChanged(nameof(CanAction));

    partial void OnSelectedStatusFilterChanged(BusinessOpsEnums.Option? value) => ReloadFromFirstPage();

    protected override Task<PagedResponse<BranchRequest>> FetchAsync(string? storeId, int page, int limit) =>
        _requests.ListAsync(storeId, SelectedStatusFilter?.Value, page, limit);

    [RelayCommand]
    private async Task NewRequestAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new BranchRequestWindow(_requests, _products, StoreService, IsSuperAdmin, ScopedStoreId())
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    /// <summary>Open the detail dialog; warehouse users get Approve / Reject / Fulfil there.</summary>
    [RelayCommand]
    private async Task OpenRequestAsync()
    {
        if (SelectedItem == null) return;
        var dlg = new BranchRequestDetailWindow(SelectedItem, _requests, _transfers, CanAction)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task CancelRequestAsync()
    {
        var row = SelectedItem;
        if (row == null) return;
        if (!row.IsPending) { DialogService.Warning("Only pending requests can be cancelled.", "Branch Requests"); return; }
        if (!DialogService.Confirm($"Cancel request {row.RefNo}?", "Cancel Request")) return;
        try
        {
            SetBusy(true, "Cancelling…");
            await _requests.CancelAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false); }
    }
}
