using System.Collections.ObjectModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Transfer report — flattened warehouse→store transfer lines: Transfer No, Product,
/// Qty, Cost, Status. Filters From/To/Product; scope by destination store.
/// </summary>
public partial class TransferReportViewModel : ReportListViewModel
{
    private readonly IReportAnalyticsService _reports;

    public ObservableCollection<TransferReportRow> Rows { get; } = new();

    protected override string ModuleKey => AppModules.Transfers;
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => true; // Product name filter

    public TransferReportViewModel(
        IReportAnalyticsService reports,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _reports = reports;
    }

    // -- Export (Excel / PDF) --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<TransferReportRow>()
        .Text("Transfer No", r => r.TransferNo.ToString())
        .Text("Ref No", r => r.RefNo)
        .Date("Date", r => r.Date)
        .Text("Product", r => r.ProductName)
        .Decimal("Qty", r => r.Qty, ExportTotal.Sum)
        .Currency("Cost", r => r.Cost, ExportTotal.Sum)
        .Text("Status", r => r.Status)
        .Text("Store", r => r.StoreName)
        .Build();

    public override string ExportTitle => "Transfer Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var rows = await _reports.GetTransfersAsync(query);
        return new ExportPage(rows.Cast<object>().ToList(), rows.Count);
    }

    protected override async Task LoadAsync()
    {
        var rows = await _reports.GetTransfersAsync(BuildQuery());
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ResultTotal = Rows.Sum(r => r.Cost);
        TotalCount = Rows.Count;
        TotalPages = 1;
        Page = 1;
    }
}
