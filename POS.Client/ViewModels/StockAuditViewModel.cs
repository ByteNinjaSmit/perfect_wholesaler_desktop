using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Views.StockAudits;

namespace POS.Client.ViewModels;

/// <summary>Stock Audit — physical counts reconciled against system stock.</summary>
public partial class StockAuditViewModel : ScopedPagedListViewModel<StockAudit>
{
    private readonly IStockAuditService _audits;
    private readonly IStockLocationProvider _locations;

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<StockAudit>()
        .Text("Ref No", r => r.RefNo)
        .Date("Date", r => r.Date)
        .Text("Location", r => r.LocationName)
        .Decimal("System Qty", r => r.TotalSystemQty, ExportTotal.Sum)
        .Decimal("Counted Qty", r => r.TotalCountedQty, ExportTotal.Sum)
        .Decimal("Variance Qty", r => r.TotalVarianceQty, ExportTotal.Sum)
        .Currency("Shortage Value", r => r.ShortageValue, ExportTotal.Sum)
        .Currency("Excess Value", r => r.ExcessValue, ExportTotal.Sum)
        .Currency("Net Variance", r => r.NetVarianceValue, ExportTotal.Sum)
        .Text("Adjustments", r => r.AppliedLabel)
        .Text("Notes", r => r.Notes)
        .Build();

    public override string ExportTitle => "Stock Audit";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override string EntityLabel => "stock audits";

    public StockAuditViewModel(
        IStockAuditService audits, IStockLocationProvider locations,
        IStoreService storeService, IAuthService authService, IPermissionService permissions,
        ITabularExportService exporter)
        : base(storeService, authService, permissions, AppModules.StockAudit, exporter)
    {
        _audits = audits;
        _locations = locations;
    }

    protected override Task<PagedResponse<StockAudit>> FetchAsync(string? storeId, int page, int limit) =>
        _audits.ListAsync(storeId, null, page, limit);

    [RelayCommand]
    private async Task NewAuditAsync()
    {
        if (!CanCreate) { DialogService.Warning("You don't have permission.", "Access Denied"); return; }
        var dlg = new StockAuditWindow(_audits, _locations, ScopedStoreId())
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() == true) await LoadAsync();
    }

    [RelayCommand]
    private async Task ViewAuditAsync()
    {
        if (SelectedItem == null) return;
        try
        {
            SetBusy(true, "Loading audit…");
            var full = await _audits.GetByIdAsync(SelectedItem.Id);
            SetBusy(false);
            if (full == null) return;
            new StockAuditDetailWindow(full) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
        }
        catch (Exception ex) { SetError($"Failed to load audit: {ex.Message}"); }
    }
}
