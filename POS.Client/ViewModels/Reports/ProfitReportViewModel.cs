using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Scoped Profit Report. Reuses the shared report filter bar (date range +
/// financial year + store scope) and renders batch-cost based profit as four
/// figures for the selected scope, a card per location (Warehouse / each Store)
/// and a per-product drilldown grid. Status / bill-type / payment / search filters are hidden —
/// profit is always confirmed-invoice based.
///
/// Scope (enforced by the server from the token):
///   • super admin, All Stores → company + warehouse + every store card.
///   • super admin, one store   → that store card only.
///   • store-scoped user        → their own store card only.
/// </summary>
public partial class ProfitReportViewModel : ReportListViewModel
{
    private readonly IProfitReportService _profit;

    /// <summary>One card per location; the scope's total is <see cref="Totals"/>.</summary>
    public ObservableCollection<ProfitCardItem> Cards { get; } = new();
    public ObservableCollection<ProfitProductRow> ProductRows { get; } = new();

    [ObservableProperty] private bool _hasProducts;
    [ObservableProperty] private bool _hasLocations;
    /// <summary>Sales, cost, profit and margin of the scope the report was loaded for.</summary>
    [ObservableProperty] private ProfitCardItem _totals = new();
    /// <summary>Name of that scope (company, warehouse or store).</summary>
    [ObservableProperty] private string _scopeCaption = string.Empty;

    protected override string ModuleKey => AppModules.Sales;

    /// <summary>Reports ▸ Send on WhatsApp (shared dialog, see ReportListViewModel).</summary>
    public override string? WhatsAppShareReportType => ReportShareConstants.Profit;

    // Profit has no status / bill-type / payment / search filters, but is scope-aware.
    public override bool SupportsScope => true;
    public override bool ShowTypeFilters => false;
    public override bool ShowStatusFilter => false;
    public override bool ShowSearch => false;

    public ProfitReportViewModel(
        IProfitReportService profit,
        IFinancialYearService financialYearService,
        IStoreService storeService,
        IAuthService auth,
        IPermissionService permissions,
        ITabularExportService exporter)
        : base(financialYearService, storeService, auth, permissions, exporter)
    {
        _profit = profit;
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var summary = await _profit.GetSummaryAsync(query);
        var products = await _profit.GetByProductAsync(query);

        Cards.Clear();
        foreach (var card in BuildCardList(summary).Where(c => !c.IsTotal)) Cards.Add(card);
        HasLocations = Cards.Count > 0;

        ProductRows.Clear();
        foreach (var p in products) ProductRows.Add(p);
        HasProducts = ProductRows.Count > 0;

        // The company figure when the server sends one, else (store users, one picked store) the stores shown.
        Totals = MakeCard("Total", string.Empty, summary.Company ?? ProfitFigure.Sum(summary.Stores), isTotal: true);
        ScopeCaption = ExportScope ?? string.Empty;
        ResultTotal = Totals.Profit;

        // Summary report — pagination is not used.
        TotalCount = ProductRows.Count;
        TotalPages = 1;
        Page = 1;
    }

    private static List<ProfitCardItem> BuildCardList(ProfitSummary summary)
    {
        var cards = new List<ProfitCardItem>();

        if (summary.Company != null)
            cards.Add(MakeCard("Company Total", "All entities", summary.Company, isTotal: true));

        if (summary.Warehouse != null)
        {
            var direct = summary.Warehouse.FromDirectSales?.Profit ?? 0m;
            var franchise = summary.Warehouse.FromFranchiseSales?.Profit ?? 0m;
            cards.Add(MakeCard(
                summary.Warehouse.Name,
                $"Direct {direct:N0}  •  Franchise {franchise:N0}",
                summary.Warehouse));
        }

        foreach (var store in summary.Stores)
            cards.Add(MakeCard(store.Name, "Store retail", store));

        return cards;
    }

    // -- Export (Excel / PDF): per-product grid as rows, entity profit cards as sections --
    private static readonly IReadOnlyList<ExportColumn> ExportCols = ExportColumnBuilder.For<ProfitProductRow>()
        .Text("Product", r => r.Name)
        .Decimal("Qty Sold", r => r.QtySold, ExportTotal.Sum)
        .Currency("Revenue", r => r.Revenue, ExportTotal.Sum)
        .Currency("Cost", r => r.Cost, ExportTotal.Sum)
        .Currency("Profit", r => r.Profit, ExportTotal.Sum)
        .Percent("Margin", r => r.MarginPct)
        .Build();

    private IReadOnlyList<ExportSection> _exportSections = Array.Empty<ExportSection>();

    public override string ExportTitle => "Profit Report";
    public override IReadOnlyList<ExportColumn> ExportColumns => ExportCols;
    public override IReadOnlyList<ExportSection> ExportSections() => _exportSections;

    protected override async Task<ExportPage> FetchPageAsync(ReportQuery query, CancellationToken ct)
    {
        var summary = await _profit.GetSummaryAsync(query);
        var products = await _profit.GetByProductAsync(query);

        _exportSections = BuildCardList(summary)
            .Select(c => new ExportSection(c.Title, new List<(string, string)>
            {
                ("Basis", c.Subtitle),
                ("Revenue", ExportFormatting.FormatInr(c.Revenue)),
                ("Cost", ExportFormatting.FormatInr(c.Cost)),
                ("Profit", ExportFormatting.FormatInr(c.Profit)),
                ("Margin", ExportFormatting.FormatCell(ExportCellKind.Percent, c.MarginPct)),
            }))
            .ToList();

        return new ExportPage(products.Cast<object>().ToList(), products.Count);
    }

    private static ProfitCardItem MakeCard(string title, string subtitle, ProfitFigure figure, bool isTotal = false) => new()
    {
        Title = title,
        Subtitle = subtitle,
        Revenue = figure.Revenue,
        Cost = figure.Cost,
        Profit = figure.Profit,
        MarginPct = figure.MarginPct,
        IsTotal = isTotal,
    };
}
