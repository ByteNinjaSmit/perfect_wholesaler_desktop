using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Builds the dashboard KPI snapshot from the individual module APIs. There is
/// no backend /dashboard endpoint (the old client hit one that 404s), so the
/// numbers are composed here from sales, purchases, inventory, products and the
/// party ledger. Every section is fetched independently and tolerates failure,
/// so one slow/erroring endpoint never blanks the whole screen.
/// </summary>
public class DashboardService : IDashboardService
{
    private readonly ISalesService _sales;
    private readonly IPurchaseService _purchases;
    private readonly IInventoryService _inventory;
    private readonly IProductService _products;
    private readonly HttpClient _http;
    private readonly IPermissionService _permissions;

    private const int LowStockPreviewCount = 12;
    private const int RecentSalesCount = 8;

    public DashboardService(
        ISalesService sales,
        IPurchaseService purchases,
        IInventoryService inventory,
        IProductService products,
        IHttpClientFactory factory,
        IPermissionService permissions)
    {
        _permissions = permissions;
        _sales = sales;
        _purchases = purchases;
        _inventory = inventory;
        _products = products;
        _http = factory.CreateClient("POS");
    }

    public async Task<DashboardStats> GetStatsAsync()
    {
        var today = POS.Client.Helpers.IstDateTime.Today;

        // Run every section in parallel; each returns its own partial result and
        // swallows its own errors so a single 404/timeout can't sink the rest.
        var salesTask = SafeAsync(() => LoadSalesAsync(today));
        // Purchases are head-office only; the server refuses store users.
        var purchaseTask = _permissions.CanSeeSuppliers
            ? SafeAsync(() => LoadPurchaseTotalAsync(today))
            : Task.FromResult(0m);
        var lowStockTask = SafeAsync(LoadLowStockAsync);
        var productCountTask = SafeAsync(LoadProductCountAsync);
        var balancesTask = SafeAsync(LoadBalancesAsync);

        await Task.WhenAll(salesTask, purchaseTask, lowStockTask, productCountTask, balancesTask);

        var (todaySales, recentSales) = salesTask.Result;
        var (lowStockCount, lowStockItems) = lowStockTask.Result;
        var (receivable, payable) = balancesTask.Result;

        return new DashboardStats
        {
            TodaySales      = todaySales,
            TodayPurchase   = purchaseTask.Result,
            TotalProducts   = productCountTask.Result,
            LowStockCount   = lowStockCount,
            TotalReceivable = receivable,
            TotalPayable    = _permissions.CanSeeSuppliers ? payable : 0m,
            LowStockItems   = lowStockItems ?? new List<StockItem>(),
            RecentSales     = recentSales ?? new List<RecentSale>(),
        };
    }

    private async Task<(decimal Total, List<RecentSale> Recent)> LoadSalesAsync(DateTime today)
    {
        var sales = await _sales.GetTodayListAsync();
        decimal total = sales.Sum(s => s.GrandTotal);

        var recent = sales
            .OrderByDescending(s => s.BillDate)
            .Take(RecentSalesCount)
            .Select(s => new RecentSale
            {
                BillNo       = s.BillNo,
                CustomerName = string.IsNullOrWhiteSpace(s.CustomerEnglishName) ? "Walk-in" : s.CustomerEnglishName,
                Amount       = s.GrandTotal,
                BillDate     = s.BillDate,
                BillType     = s.BillType,
            })
            .ToList();

        return (total, recent);
    }

    private async Task<decimal> LoadPurchaseTotalAsync(DateTime today)
    {
        var page = await _purchases.GetAllAsync(from: today, to: today, page: 1, pageSize: 200);
        return page.Items.Sum(p => p.GrandTotal);
    }

    private async Task<(int Count, List<StockItem> Items)> LoadLowStockAsync()
    {
        var page = await _inventory.GetInventoryAsync(stockFilter: "low", page: 1, limit: LowStockPreviewCount);
        var items = page.Items.Select(i => new StockItem
        {
            Name  = i.ProductName,
            Batch = string.Empty,
            Stock = (int)Math.Round(i.AvailableQty),
        }).ToList();

        // Prefer the server's total count; fall back to the page size.
        var count = page.TotalCount > 0 ? page.TotalCount : items.Count;
        return (count, items);
    }

    private async Task<int> LoadProductCountAsync()
    {
        var page = await _products.GetAllAsync(page: 1, pageSize: 1);
        return page.TotalCount;
    }

    // Receivable = money customers owe us; Payable = money we owe suppliers.
    // Derived from GET /ledger/parties (signed balances per party).
    private async Task<(decimal Receivable, decimal Payable)> LoadBalancesAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<PartyBalanceRow>>>("ledger/parties");
        var rows = resp?.Data ?? new List<PartyBalanceRow>();

        decimal receivable = rows
            .Where(r => !IsSupplier(r.Type) && r.Balance > 0)
            .Sum(r => r.Balance);

        decimal payable = rows
            .Where(r => IsSupplier(r.Type) && r.Balance > 0)
            .Sum(r => r.Balance);

        return (receivable, payable);
    }

    private static bool IsSupplier(string? type) =>
        string.Equals(type, "supplier", StringComparison.OrdinalIgnoreCase);

    // Wraps a section loader so its failure yields default(T) instead of
    // throwing and aborting the whole dashboard aggregation.
    private static async Task<T> SafeAsync<T>(Func<Task<T>> loader)
    {
        try { return await loader(); }
        catch { return default!; }
    }

    private sealed class PartyBalanceRow
    {
        [JsonPropertyName("type")]    public string? Type   { get; set; }
        [JsonPropertyName("balance")] public decimal Balance { get; set; }
    }
}
