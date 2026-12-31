using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using ClosedXML.Excel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Import;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.StockReduction;
using Xunit;

namespace POS.Client.Tests.Stock;

/// <summary>Stock reduction: entry rules, availability handling, Excel parsing and module registration.</summary>
[Collection(DialogHook.Collection)]
public sealed class StockReductionTests : IDisposable
{
    private readonly Func<string, string, bool>? _previous = DialogService.Interceptor;
    private readonly List<string> _messages = new();
    private bool _confirm = true;

    public StockReductionTests()
    {
        // Only this feature's dialogs are recorded and answered; everything else keeps the process-wide guard.
        DialogService.Interceptor = (message, title) =>
        {
            if (!title.Contains(StockReductionConstants.Title)) return _previous?.Invoke(message, title) ?? false;
            _messages.Add(message);
            return _confirm;
        };
    }

    public void Dispose() => DialogService.Interceptor = _previous;

    // ── Fakes ──────────────────────────────────────────────────────────

    private sealed class FakeStock : IStockReductionService
    {
        public decimal Available { get; set; } = 10;
        public bool OmitReply { get; set; }
        /// <summary>When set, availability replies are completed by the test.</summary>
        public List<TaskCompletionSource<StockAvailabilityReply>>? Pending { get; set; }
        public List<StockAvailabilityRequest> AvailabilityRequests { get; } = new();
        public List<CreateStockReductionRequest> Created { get; } = new();
        public Exception? CreateFailure { get; set; }

        public static StockAvailabilityReply Reply(decimal available, params string[] ids) => new()
        {
            Items = ids.Select(id => new StockAvailability { ProductId = id, Available = available }).ToList(),
        };

        public Task<StockAvailabilityReply> AvailabilityAsync(StockAvailabilityRequest request)
        {
            AvailabilityRequests.Add(request);
            if (Pending != null)
            {
                var source = new TaskCompletionSource<StockAvailabilityReply>();
                Pending.Add(source);
                return source.Task;
            }
            return Task.FromResult(OmitReply ? new StockAvailabilityReply() : Reply(Available, request.ProductIds.ToArray()));
        }

        public Task<StockReductionEntry?> CreateAsync(CreateStockReductionRequest request)
        {
            Created.Add(request);
            return CreateFailure != null
                ? Task.FromException<StockReductionEntry?>(CreateFailure)
                : Task.FromResult<StockReductionEntry?>(new StockReductionEntry { RefNo = "1" });
        }

        public Task<PagedResponse<StockReductionEntry>> ListAsync(string? locationType, string? locationId, string? status, int page, int limit)
            => throw new NotSupportedException();
        public Task<StockReductionEntry?> GetByIdAsync(string id) => throw new NotSupportedException();
        public Task<StockReductionEntry?> CancelAsync(string id, string reason) => throw new NotSupportedException();
    }

    private sealed class FakeLocations : IStockLocationProvider
    {
        public Task<List<StockLocation>> GetForCurrentUserAsync() => Task.FromResult(new List<StockLocation>
        {
            new() { Id = "wh1", Name = "Main", IsWarehouse = true },
            new() { Id = "st1", Name = "Branch" },
        });
    }

    private sealed class StubAuth : IAuthService
    {
        public StubAuth(UserInfo user) => CurrentUser = user;
        public UserInfo? CurrentUser { get; }
        public bool IsAuthenticated => true;
        public string? Token => "t";
        public event EventHandler<UserInfo?>? AuthStateChanged { add { } remove { } }
        public event EventHandler? SessionExpired { add { } remove { } }
        public Task<AuthResponse> LoginAsync(LoginRequest request) => throw new NotSupportedException();
        public Task<bool> RefreshTokenAsync(string? failedToken = null) => throw new NotSupportedException();
        public Task<bool> TryRestoreSessionAsync() => throw new NotSupportedException();
        public void Logout() { }
    }

    private static PermissionService Permissions(string role, string? storeId) => new(new StubAuth(new UserInfo
    {
        Role = role,
        StoreId = storeId,
        Permissions = new() { new ModulePermission { Module = AppModules.StockReduction, Create = true, Read = true, Delete = true } },
    }));

    private static Product Product(string id, bool active = true) =>
        new() { Id = id, Name = $"Item {id}", Barcode = $"BC{id}", Unit = "pcs", IsActive = active };

    private static async Task<StockReductionEntryViewModel> Entry(FakeStock stock)
    {
        var vm = new StockReductionEntryViewModel(
            stock, new FakeLocations(), new StockReductionExcelImportService(null!), Permissions(AppRoles.SuperAdmin, null));
        await vm.LoadAsync(null);
        vm.Reason = "Damaged";
        return vm;
    }

    // ── Rules ──────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ReportsTheFirstProblem()
    {
        var today = new DateTime(2026, 12, 25);
        var lines = new[] { new StockReductionLine(Product("1")) };

        Assert.Null(StockReductionRules.Validate(true, today, today, "r", lines));
        Assert.Contains("location", StockReductionRules.Validate(false, today, today, "r", lines));
        Assert.Contains("future", StockReductionRules.Validate(true, today.AddDays(1), today, "r", lines));
        Assert.Contains("financial year", StockReductionRules.Validate(true, new DateTime(2026, 3, 31), today, "r", lines));
        Assert.Contains("reason", StockReductionRules.Validate(true, today, today, " ", lines));
        Assert.Contains("at least one", StockReductionRules.Validate(true, today, today, "r", Array.Empty<StockReductionLine>()));

        lines[0].Qty = 0;
        Assert.Contains("greater than 0", StockReductionRules.Validate(true, today, today, "r", lines));
    }

    [Fact]
    public void StockProblem_NamesShortAndUncheckedProducts()
    {
        var enough = new StockReductionLine(Product("1")) { Available = 5, Qty = 5 };
        var over = new StockReductionLine(Product("2")) { Available = 2, Qty = 2.5m };
        var unknown = new StockReductionLine(Product("3"));

        Assert.Null(StockReductionRules.StockProblem("Main", new[] { enough }));

        var shortage = StockReductionRules.StockProblem("Main", new[] { enough, over })!;
        Assert.Contains("Item 2: available 2, entered 2.5", shortage);
        Assert.DoesNotContain("Item 1", shortage);

        var unchecked_ = StockReductionRules.StockProblem("Main", new[] { enough, unknown })!;
        Assert.Contains("could not be checked", unchecked_);
        Assert.Contains("Item 3", unchecked_);
    }

    [Fact]
    public void ConfirmationText_ShowsLocationLinesQtyAndTheWarning()
    {
        var lines = new[]
        {
            new StockReductionLine(Product("1")) { Qty = 2 },
            new StockReductionLine(Product("2")) { Qty = 0.5m },
        };

        var text = StockReductionRules.ConfirmationText("Main", lines);

        Assert.Contains("Location: Main", text);
        Assert.Contains("Lines: 2", text);
        Assert.Contains("Total quantity: 2.5", text);
        Assert.Contains("This removes the stock now.", text);
    }

    // ── Entry screen ───────────────────────────────────────────────────

    [Fact]
    public async Task AddingAProduct_ShowsItsStock_EvenWhenInactive()
    {
        var stock = new FakeStock { Available = 4 };
        var vm = await Entry(stock);

        vm.AddProduct(Product("1", active: false));
        vm.AddProduct(Product("1", active: false));

        var line = Assert.Single(vm.Lines);
        Assert.Equal(2m, line.Qty);
        Assert.Equal(4m, line.Available);
        Assert.Equal(2m, line.After);
        Assert.False(line.IsShort);
        Assert.Single(stock.AvailabilityRequests);
    }

    [Fact]
    public async Task LocationChange_AsksOnceForAllLines_AndIgnoresTheLateReply()
    {
        var stock = new FakeStock { Pending = new() };
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));
        vm.AddProduct(Product("2"));          // two warehouse requests are still in flight

        vm.SelectedLocation = vm.Locations[1];
        Assert.All(vm.Lines, l => Assert.Null(l.Available));
        Assert.Equal(3, stock.Pending.Count);
        Assert.Equal(new[] { "1", "2" }, stock.AvailabilityRequests[2].ProductIds);
        Assert.Equal(OpeningStockConstants.LocationStore, stock.AvailabilityRequests[2].LocationType);

        stock.Pending[2].SetResult(FakeStock.Reply(7, "1", "2"));
        stock.Pending[0].SetResult(FakeStock.Reply(99, "1"));
        stock.Pending[1].SetResult(FakeStock.Reply(99, "2"));

        Assert.All(vm.Lines, l => Assert.Equal(7m, l.Available));
    }

    [Fact]
    public async Task Save_IsBlocked_WhenFreshStockIsShort()
    {
        var stock = new FakeStock { Available = 10 };
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));
        vm.Lines[0].Qty = 5;
        stock.Available = 3;                  // sold meanwhile

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Empty(stock.Created);
        Assert.False(vm.WasSaved);
        Assert.Contains("Item 1: available 3, entered 5", Assert.Single(_messages));
    }

    [Fact]
    public async Task Save_IsBlocked_WhenTheStockStaysUnknown()
    {
        var stock = new FakeStock { OmitReply = true };
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Empty(stock.Created);
        Assert.Contains("could not be checked", Assert.Single(_messages));
    }

    [Fact]
    public async Task Save_PostsNothing_WhenNotConfirmed()
    {
        _confirm = false;
        var stock = new FakeStock();
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Empty(stock.Created);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Save_PostsTheQuantities_WithoutAnyNull()
    {
        var stock = new FakeStock();
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));
        vm.Lines[0].Qty = 2.5m;

        await vm.SaveCommand.ExecuteAsync(null);

        var request = Assert.Single(stock.Created);
        Assert.Equal(OpeningStockConstants.LocationWarehouse, request.LocationType);
        Assert.Equal("wh1", request.LocationId);
        Assert.Equal("Damaged", request.Reason);
        Assert.Equal(2.5m, Assert.Single(request.Items).Qty);
        Assert.DoesNotContain("null", JsonSerializer.Serialize(request));
        Assert.True(vm.WasSaved);
    }

    [Fact]
    public async Task Retry_AfterALostReply_ReachesTheServerWithTheSameRequestId()
    {
        var stock = new FakeStock { CreateFailure = new HttpRequestException("connection lost") };
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));
        vm.Lines[0].Qty = 8;
        await vm.SaveCommand.ExecuteAsync(null);

        stock.Available = 2;                  // the lost post had already removed the stock
        stock.CreateFailure = null;
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(2, stock.Created.Count);
        Assert.Equal(stock.Created[0].ClientRequestId, stock.Created[1].ClientRequestId);
        Assert.True(vm.WasSaved);
    }

    [Fact]
    public async Task Retry_AfterARejection_StillChecksTheStock()
    {
        var stock = new FakeStock
        {
            CreateFailure = new ApiException("Not enough stock", HttpStatusCode.BadRequest, "INVENTORY_INSUFFICIENT_STOCK", null),
        };
        var vm = await Entry(stock);
        vm.AddProduct(Product("1"));
        vm.Lines[0].Qty = 8;
        await vm.SaveCommand.ExecuteAsync(null);

        stock.Available = 2;
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Single(stock.Created);
    }

    // ── Excel ──────────────────────────────────────────────────────────

    [Fact]
    public void Import_ParsesRows_AndFlagsBadOnes()
    {
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add(StockReductionImportColumns.TemplateSheetName);
            ws.Cell(1, 1).Value = "Code"; ws.Cell(1, 2).Value = "Qty";
            ws.Cell(2, 1).Value = 8901234567890d; ws.Cell(2, 2).Value = 1.5;
            ws.Cell(3, 1).Value = "A2"; ws.Cell(3, 2).Value = 0;
            ws.Cell(4, 1).Value = "A3";
            wb.SaveAs(ms);
        }
        ms.Position = 0;

        var result = new StockReductionImportResult();
        var row = Assert.Single(new StockReductionExcelImportService(null!).Parse(ms, result));

        Assert.Equal("8901234567890", row.Barcode);
        Assert.Equal(1.5m, row.Quantity);
        Assert.Equal(new[] { 3, 4 }, result.Issues.Select(i => i.RowNumber).ToArray());
    }

    [Fact]
    public void Import_TemplateRoundTrips()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
        try
        {
            var service = new StockReductionExcelImportService(null!);
            service.WriteTemplate(path);
            using var stream = File.OpenRead(path);
            var result = new StockReductionImportResult();

            Assert.Equal(24m, Assert.Single(service.Parse(stream, result)).Quantity);
            Assert.Empty(result.Issues);
        }
        finally { File.Delete(path); }
    }

    // ── Registration ───────────────────────────────────────────────────

    [Fact]
    public void Module_IsRegistered_AndHeadOfficeOnly()
    {
        Assert.Equal("stock_reduction", AppModules.StockReduction);
        Assert.Single(ModuleCatalog.All.Select(m => m.Key), AppModules.StockReduction);
        Assert.Contains(AppModules.StockReduction, CentralOnlyModules.Keys);

        Assert.True(Permissions("warehouse_manager", null).CanCreate(AppModules.StockReduction));
        var store = Permissions("manager", "st1");
        Assert.False(store.CanCreate(AppModules.StockReduction));
        Assert.False(store.CanRead(AppModules.StockReduction));
        Assert.False(store.CanDelete(AppModules.StockReduction));
    }
}
