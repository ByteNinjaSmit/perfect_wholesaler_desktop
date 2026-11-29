using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Salesperson-wise sales report. Reuses the shared report filter bar (date range +
/// financial year + store). Store-scoped users are locked to their own store by the
/// base class (<c>EffectiveStoreId</c>) and by the server token scope.
/// Summary report: no pagination; status / type / search filters are hidden.
/// </summary>
public partial class SalespersonReportViewModel : ReportListViewModel
{
    private readonly ISalespersonReportService _report;

    public ObservableCollection<SalespersonRow> Rows { get; } = new();

    [ObservableProperty] private SalespersonTotals _totals = new();
    [ObservableProperty] private decimal _overallAvgBill;
    [ObservableProperty] private bool _hasRows;

    protected override string ModuleKey => AppModules.Sales;

    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public SalespersonReportViewModel(
        ISalespersonReportService report,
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
        var summary = await _report.GetSummaryAsync(BuildQuery());

        Rows.Clear();
        foreach (var row in summary.Rows) Rows.Add(row);
        HasRows = Rows.Count > 0;

        Totals = summary.Totals;
        OverallAvgBill = summary.Totals.InvoiceCount > 0
            ? summary.Totals.NetSales / summary.Totals.InvoiceCount
            : 0m;

        ResultTotal = summary.Totals.NetSales;

        // Summary report: pagination is not used.
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<SalespersonRow>()
        .Text("Salesperson", r => r.Name)
        .Integer("Invoices", r => r.InvoiceCount, ExportTotal.Sum)
        .Decimal("Qty", r => r.TotalQty, ExportTotal.Sum)
        .Currency("Gross Sales", r => r.GrossSales, ExportTotal.Sum)
        .Currency("Returns", r => r.Returns, ExportTotal.Sum)
        .Currency("Net Sales", r => r.NetSales, ExportTotal.Sum)
        .Currency("Avg Bill", r => r.AvgBill)
        .Build();

    public override string ExportTitle => "Salesperson Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var summary = await _report.GetSummaryAsync(query);
        return new ExportPage(summary.Rows.Cast<object>().ToList(), summary.Rows.Count);
    }
}
