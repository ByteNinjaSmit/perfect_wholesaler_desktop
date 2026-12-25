using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Stock;

/// <summary>Item history sidebar: row texts, paging, and late replies.</summary>
public class ProductHistoryTests
{
    private sealed class FakeInventory : IInventoryService
    {
        public List<(string Product, string? Store, bool Warehouse, int Page)> Requests { get; } = new();
        public Func<string, int, Task<PagedResponse<ProductHistoryEntry>>> Reply { get; set; } = (_, _) => Task.FromResult(Page(0));

        public static PagedResponse<ProductHistoryEntry> Page(int total, params string[] ids) => new()
        {
            Items = ids.Select(id => new ProductHistoryEntry { Id = id }).ToList(),
            TotalCount = total, Page = 1, PageSize = ProductHistoryConstants.PageSize,
        };

        public Task<PagedResponse<ProductHistoryEntry>> GetProductHistoryAsync(
            string productId, string? storeId, bool warehouse, int page, int limit, CancellationToken ct = default)
        {
            Requests.Add((productId, storeId, warehouse, page));
            return Reply(productId, page);
        }

        public Task<List<StockItem>> GetStockAsync(string? search = null) => throw new NotSupportedException();
        public Task<int> GetStockByProductIdAsync(int productId) => throw new NotSupportedException();
        public Task<PagedResponse<InventoryItem>> GetInventoryAsync(string? storeId = null, bool warehouse = false, string? search = null,
            string? stockFilter = null, int page = 1, int limit = 30, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<InventoryValuation> GetInventorySummaryAsync(string? storeId = null, bool warehouse = false, string? search = null,
            string? stockFilter = null) => throw new NotSupportedException();
    }

    private static InventoryItem Item(string id) => new() { Quantity = 40, Product = new InventoryProduct { Id = id, Name = "Item " + id, Unit = "pcs" } };

    [Theory]
    [InlineData("opening_stock", 20, "Opening stock added", "+20", ProductHistoryConstants.AddedColor)]
    [InlineData("opening_stock", -20, "Opening stock cancelled", "-20", ProductHistoryConstants.ReducedColor)]
    [InlineData("stock_reduction", -3, "Stock reduced", "-3", ProductHistoryConstants.ReducedColor)]
    [InlineData("sale", -1, "Sold", "-1", ProductHistoryConstants.ReducedColor)]
    [InlineData("reserve", 5, "Reserved", "5", ProductHistoryConstants.NeutralColor)]
    public void StockRow_SaysWhatHappened(string action, int qty, string title, string qtyText, string color)
    {
        var row = new ProductHistoryEntry { Kind = "stock", Action = action, QtyChange = qty };

        Assert.Equal(title, row.Title);
        Assert.Equal(qtyText, row.QtyText);
        Assert.Equal(color, row.Color);
        Assert.Empty(row.ChangesText);
    }

    [Fact]
    public void ServerJson_FillsStockAndPriceRows()
    {
        const string json = """
            [{"id":"1","kind":"stock","at":"2026-12-25T05:00:00.000Z","action":"opening_stock","referenceType":"opening_stock","refNo":"7","by":"Asha","note":"first count",
              "qtyChange":20,"beforeQty":20,"afterQty":40,"rates":{"purchaseRate":500,"mrp":700,"retailRate":650,"wholesaleRate":600},"changes":[],"created":false},
             {"id":"2","kind":"price","at":"2026-12-24T05:00:00.000Z","action":"PRICE_CHANGED","referenceType":"","refNo":"","by":"Asha","note":"",
              "qtyChange":0,"beforeQty":0,"afterQty":0,"rates":null,"changes":[{"field":"retailRate","before":400,"after":450},{"field":"mrp","before":null,"after":700}],"created":false}]
            """;

        var rows = JsonSerializer.Deserialize<List<ProductHistoryEntry>>(json)!;

        Assert.Equal("Stock 20 → 40", rows[0].StockText);
        Assert.Equal("Cost ₹500  ·  Wholesale ₹600  ·  Retail ₹650  ·  MRP ₹700", rows[0].RatesText);
        Assert.Equal("25 Dec 2026, 10:30 AM  ·  No. 7  ·  by Asha", rows[0].Footer);
        Assert.Equal("Price changed", rows[1].Title);
        Assert.Equal("Retail: ₹400 → ₹450\nMRP: ₹700", rows[1].ChangesText);
        Assert.Empty(rows[1].QtyText);
        Assert.Empty(rows[1].StockText);
    }

    [Fact]
    public async Task Open_LoadsTheShownLocation_ThenOlderRowsWithoutRepeats()
    {
        var api = new FakeInventory
        {
            Reply = (_, page) => Task.FromResult(page == 1 ? FakeInventory.Page(25, "c", "b") : FakeInventory.Page(25, "b", "a")),
        };
        var vm = new ProductHistoryViewModel(api);

        await vm.OpenAsync(Item("p1"), "s1", false, "Main Store");
        Assert.True(vm.IsOpen);
        Assert.True(vm.HasMore);
        await vm.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(new[] { ("p1", (string?)"s1", false, 1), ("p1", "s1", false, 2) }, api.Requests);
        Assert.Equal(new[] { "c", "b", "a" }, vm.Entries.Select(e => e.Id));
        Assert.False(vm.HasMore);
    }

    [Fact]
    public async Task LateReplyOfThePreviousItem_IsDropped()
    {
        var slow = new TaskCompletionSource<PagedResponse<ProductHistoryEntry>>();
        var api = new FakeInventory { Reply = (id, _) => id == "p1" ? slow.Task : Task.FromResult(FakeInventory.Page(1, "second")) };
        var vm = new ProductHistoryViewModel(api);

        var first = vm.OpenAsync(Item("p1"), null, true, "Warehouse");
        vm.CloseCommand.Execute(null);
        await vm.OpenAsync(Item("p2"), null, true, "Warehouse");
        slow.SetResult(FakeInventory.Page(1, "first"));
        await first;

        Assert.Equal(new[] { "second" }, vm.Entries.Select(e => e.Id));
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task FailedLoad_ShowsTheReasonInThePanel()
    {
        var vm = new ProductHistoryViewModel(new FakeInventory { Reply = (_, _) => throw new InvalidOperationException("offline") });

        await vm.OpenAsync(Item("p1"), null, true, "Warehouse");

        Assert.Contains("offline", vm.Error);
        Assert.False(vm.IsLoading);
    }
}
