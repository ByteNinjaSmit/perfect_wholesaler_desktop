using System.IO;
using System.Threading;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Models.Labels;
using POS.Client.Services.Interfaces;
using POS.Client.Services.Labels;
using POS.Client.Tests.Help;
using POS.Client.ViewModels;
using POS.Client.Views.Products;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class PrintIntegrationTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _testFile;
    private readonly LabelTemplateStore _store;

    public PrintIntegrationTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "pw_print_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        _testFile = Path.Combine(_testDir, "test-templates.json");
        _store = new LabelTemplateStore(_testFile);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, true);
        }
        catch { /* cleanup */ }
    }

    private static void RunInSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    [Fact]
    public void BarcodePrintWindow_SelectsRememberedTemplate()
    {
        RunInSta(() =>
        {
            var targetId = BuiltInLabelTemplates.Id66x35;
            _store.SetLastUsedTemplateId(LabelDesignerConstants.ScreenSinglePrint, targetId);

            var product = new Product
            {
                Id = "p-1",
                Name = "Single Item",
                Barcode = "12345678",
                RetailRate = 120m,
                Mrp = 150m
            };

            var window = new BarcodePrintWindow(
                product,
                user: new UserInfo { Role = AppRoles.SuperAdmin },
                storeService: null,
                templateStore: _store,
                permissions: new FakePermissions(isSuperAdmin: true));

            var selected = window.SelectedTemplate;
            Assert.NotNull(selected);
            Assert.Equal(targetId, selected.Id);

            window.Close();
        });
    }

    [Fact]
    public void BulkBarcodeWindow_SelectsRememberedTemplate()
    {
        RunInSta(() =>
        {
            var targetId = BuiltInLabelTemplates.Id50x30;
            _store.SetLastUsedTemplateId(LabelDesignerConstants.ScreenBulkPrint, targetId);

            var window = new BulkBarcodeWindow(
                inventoryService: new FakeInventoryService(),
                user: new UserInfo { Role = AppRoles.SuperAdmin },
                storeService: null,
                templateStore: _store,
                permissions: new FakePermissions(isSuperAdmin: true));

            var selected = window.SelectedTemplate;
            Assert.NotNull(selected);
            Assert.Equal(targetId, selected.Id);

            window.Close();
        });
    }

    [Fact]
    public void RegressionCheck_AllFourBuiltInSizes_MatchLegacyStocks()
    {
        var legacySizes = BarcodeLabelPrinter.LabelSizes;
        Assert.Equal(4, legacySizes.Count);

        foreach (var size in legacySizes)
        {
            var match = BuiltInLabelTemplates.All.FirstOrDefault(t =>
                Math.Abs(t.WidthMm - size.WidthMm) < 0.1 &&
                Math.Abs(t.HeightMm - size.HeightMm) < 0.1 &&
                t.Columns == size.Columns);

            Assert.NotNull(match);
            Assert.Equal(size.Columns, match.Columns);
            Assert.Equal(size.WidthMm, match.WidthMm);
            Assert.Equal(size.HeightMm, match.HeightMm);

            var layout = SheetLayoutCalculator.Calculate(match);
            Assert.Equal(size.Columns, layout.Columns);
            Assert.True(layout.LabelsPerPage > 0);
        }
    }

    [Fact]
    public void BulkPrint_MultipleProductsWithQuantities_CalculatesCorrectTotals()
    {
        var p1 = new Product { Id = "1", Name = "Item A", Barcode = "111", RetailRate = 10m };
        var p2 = new Product { Id = "2", Name = "Item B", Barcode = "222", RetailRate = 20m };
        var p3 = new Product { Id = "3", Name = "Item C", Barcode = "333", RetailRate = 30m };

        var row1 = new BarcodeRowItem(p1) { Quantity = 2 };
        var row2 = new BarcodeRowItem(p2) { Quantity = 3 };
        var row3 = new BarcodeRowItem(p3) { Quantity = 5 };

        var rows = new[] { row1, row2, row3 };
        int totalQuantity = rows.Sum(r => r.Quantity);
        Assert.Equal(10, totalQuantity);

        var items = rows.Select(r => r.ToLabelItem()).ToList();
        Assert.Equal(3, items.Count);
        Assert.Equal(2, items[0].Quantity);
        Assert.Equal(3, items[1].Quantity);
        Assert.Equal(5, items[2].Quantity);
    }

    private sealed class FakeInventoryService : IInventoryService
    {
        public Task<List<StockItem>> GetStockAsync(string? search = null) => Task.FromResult(new List<StockItem>());
        public Task<int> GetStockByProductIdAsync(int productId) => Task.FromResult(0);
        public Task<PagedResponse<InventoryItem>> GetInventoryAsync(
            string? storeId = null, bool warehouse = false, string? search = null, string? stockFilter = null, int page = 1, int limit = 30,
            CancellationToken ct = default)
            => Task.FromResult(new PagedResponse<InventoryItem> { Items = new List<InventoryItem>(), TotalCount = 0, Page = 1, PageSize = 30 });
        public Task<InventoryValuation> GetInventorySummaryAsync(
            string? storeId = null, bool warehouse = false, string? search = null, string? stockFilter = null)
            => Task.FromResult(new InventoryValuation());
        public Task<PagedResponse<ProductHistoryEntry>> GetProductHistoryAsync(
            string productId, string? storeId, bool warehouse, int page, int limit, CancellationToken ct = default)
            => throw new NotSupportedException();
    }
}
