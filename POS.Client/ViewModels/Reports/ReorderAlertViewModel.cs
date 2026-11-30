using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Reorder Alerts: products whose current stock is at or below their reorder level.
/// Reuses the shared report filter bar (store filter only — stock is point-in-time, so the
/// financial-year and date filters are hidden). Store-scoped users are locked to their own
/// store by the base class (<c>EffectiveStoreId</c>) and by the server token scope.
/// Summary report: no pagination.
/// </summary>
public partial class ReorderAlertViewModel : ReportListViewModel
{
    private readonly IReorderAlertService _report;

    public ObservableCollection<ReorderAlertRow> Rows { get; } = new();

    [ObservableProperty] private ReorderAlertTotals _totals = new();
    [ObservableProperty] private bool _hasRows;

    protected override string ModuleKey => AppModules.Inventory;

    public override bool ShowFinancialYearFilter => false;
    public override bool ShowDateRange => false;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public ReorderAlertViewModel(
        IReorderAlertService report,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _report = report;
    }

    protected override async Task LoadAsync()
    {
        var summary = await _report.GetAlertsAsync(BuildQuery());

        Rows.Clear();
        foreach (var row in summary.Rows) Rows.Add(row);
        HasRows = Rows.Count > 0;

        Totals = summary.Totals;
        ResultTotal = summary.Totals.TotalShortfallQty;

        // Summary report: pagination is not used.
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<ReorderAlertRow>()
        .Text("Product", r => r.Name)
        .Text("Barcode", r => r.Barcode)
        .Decimal("Current Qty", r => r.CurrentQty)
        .Decimal("Reorder Level", r => r.ReorderLevel)
        .Decimal("Shortfall", r => r.Shortfall, ExportTotal.Sum)
        .Build();

    public override string ExportTitle => "Reorder Alerts";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var summary = await _report.GetAlertsAsync(query);
        return new ExportPage(summary.Rows.Cast<object>().ToList(), summary.Rows.Count);
    }
}
