using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>
/// Scoped Profit Report. Reuses the shared report filter bar (date range +
/// financial year + store scope) and renders batch-cost based profit as a strip
/// of per-entity cards (Company / Warehouse / each Store) plus a per-product
/// drilldown grid. Status / bill-type / payment / search filters are hidden —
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

    public ObservableCollection<ProfitCardItem> Cards { get; } = new();
    public ObservableCollection<ProfitProductRow> ProductRows { get; } = new();

    [ObservableProperty] private bool _hasProducts;

    protected override string ModuleKey => AppModules.Sales;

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
        IPermissionService permissions)
        : base(financialYearService, storeService, auth, permissions)
    {
        _profit = profit;
    }

    protected override async Task LoadAsync()
    {
        var query = BuildQuery();
        var summary = await _profit.GetSummaryAsync(query);
        var products = await _profit.GetByProductAsync(query);

        Cards.Clear();

        if (summary.Company != null)
            Cards.Add(MakeCard("Company Total", "All entities", summary.Company, isTotal: true));

        if (summary.Warehouse != null)
        {
            var direct = summary.Warehouse.FromDirectSales?.Profit ?? 0m;
            var franchise = summary.Warehouse.FromFranchiseSales?.Profit ?? 0m;
            Cards.Add(MakeCard(
                summary.Warehouse.Name,
                $"Direct {direct:N0}  •  Franchise {franchise:N0}",
                summary.Warehouse));
        }

        foreach (var store in summary.Stores)
            Cards.Add(MakeCard(store.Name, "Store retail", store));

        ProductRows.Clear();
        foreach (var p in products) ProductRows.Add(p);
        HasProducts = ProductRows.Count > 0;

        // Footer total: company profit when available, else the sum of store cards.
        ResultTotal = summary.Company?.Profit ?? summary.Stores.Sum(s => s.Profit);

        // Summary report — pagination is not used.
        TotalCount = ProductRows.Count;
        TotalPages = 1;
        Page = 1;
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
