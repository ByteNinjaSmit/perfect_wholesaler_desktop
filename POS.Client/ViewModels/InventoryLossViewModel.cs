using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.InventoryLoss;

namespace POS.Client.ViewModels;

/// <summary>Inventory Loss — write-offs for damaged / expired / missing / stolen / personal-use stock.</summary>
public partial class InventoryLossViewModel : ScopedPagedListViewModel<InventoryLossEntry>
{
    private readonly IInventoryLossService _losses;
    private readonly IProductService _products;
    private readonly IStockLocationProvider _locations;

    [ObservableProperty] private BusinessOpsEnums.Option? _selectedTypeFilter;
    [ObservableProperty] private decimal _totalLossValue;
    [ObservableProperty] private decimal _totalLossQty;

    public IReadOnlyList<BusinessOpsEnums.Option> TypeFilters => BusinessOpsEnums.LossTypeFilterOptions;

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<InventoryLossEntry>()
        .Date("Date", r => r.Date)
        .Text("Loss Type", r => r.LossTypeLabel)
        .Text("Location", r => r.LocationName)
        .Text("Items", r => r.ItemsSummary)
        .Decimal("Qty", r => r.TotalQty, ExportTotal.Sum)
        .Currency("Value", r => r.TotalValue, ExportTotal.Sum)
        .Text("Reason", r => r.Reason)
        .Build();

    public override string ExportTitle => "Inventory Loss";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override IEnumerable<(string, string)> ExtraExportFilters() =>
        string.IsNullOrEmpty(SelectedTypeFilter?.Value) ? Enumerable.Empty<(string, string)>() : new[] { ("Loss Type", SelectedTypeFilter!.Label) };

    protected override string EntityLabel => "inventory losses";

    public InventoryLossViewModel(
        IInventoryLossService losses, IProductService products, IStockLocationProvider locations,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.InventoryLoss, exporter)
    {
        _losses = losses;
        _products = products;
        _locations = locations;
        _selectedTypeFilter = TypeFilters[0];
    }

    partial void OnSelectedTypeFilterChanged(BusinessOpsEnums.Option? value) => ReloadFromFirstPage();

    protected override Task<PagedResponse<InventoryLossEntry>> FetchAsync(string? storeId, int page, int limit) =>
        _losses.ListAsync(storeId, SelectedTypeFilter?.Value, page, limit);

    protected override async Task AfterLoadAsync()
    {
        var totals = (await _losses.GetStatsAsync(ScopedStoreId()))?.Totals;
        TotalLossValue = totals?.TotalValue ?? 0;
        TotalLossQty = totals?.TotalQty ?? 0;
    }

    [RelayCommand]
    private async Task NewLossAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new InventoryLossWindow(_losses, _products, _locations, ScopedStoreId())
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private void ViewLoss()
    {
        if (SelectedItem == null) return;
        new InventoryLossDetailWindow(SelectedItem) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
    }
}
