using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

/// <summary>A stand-in for a large service: only the members a test names do something.</summary>
public class Stub<T> : DispatchProxy where T : class
{
    private Func<string, object?[], object?> _answer = (name, _) => throw new NotSupportedException(name);

    public static T Of(Func<string, object?[], object?>? answer = null)
    {
        var proxy = Create<T, Stub<T>>();
        if (answer != null) ((Stub<T>)(object)proxy)._answer = answer;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => _answer(method!.Name, args ?? Array.Empty<object?>());
}

internal sealed class FakeAnalytics : IReportAnalyticsService
{
    public List<ProductSalesRow> Sales { get; set; } = new();
    public List<ProductPurchaseRow> Purchases { get; set; } = new();
    public List<ProductPurchaseRow> Opening { get; set; } = new();
    public Exception? Failure { get; set; }
    public List<ReportQuery> Queries { get; } = new();

    public Task<List<ProductSalesRow>> GetProductSalesAsync(ReportQuery query) => Answer(query, Sales);

    public Task<List<ProductPurchaseRow>> GetProductPurchaseAsync(ReportQuery query) =>
        Answer(query, query.Source == ProductPurchaseSources.Opening ? Opening : Purchases);

    private Task<List<T>> Answer<T>(ReportQuery query, List<T> rows)
    {
        Queries.Add(query.Clone());
        return Failure != null ? Task.FromException<List<T>>(Failure) : Task.FromResult(rows.ToList());
    }

    public Task<List<TransferReportRow>> GetTransfersAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<List<FranchiseReportRow>> GetFranchiseAsync(ReportQuery query) => throw new NotSupportedException();
}

internal sealed class FakeProductReports : IProductReportService
{
    public ProductPurchaseSummary? Summary { get; set; } = new();
    public Exception? SummaryFailure { get; set; }
    public Func<Task<ProductDetail>> Detail { get; set; } = () => Task.FromResult(new ProductDetail());
    public List<(string Id, ReportQuery Query)> Asked { get; } = new();

    public Task<ProductDetail> GetSalesDetailAsync(string productId, ReportQuery query) => Ask(productId, query);
    public Task<ProductDetail> GetPurchaseDetailAsync(string productId, ReportQuery query) => Ask(productId, query);

    private Task<ProductDetail> Ask(string id, ReportQuery query)
    {
        Asked.Add((id, query.Clone()));
        return Detail();
    }

    public Task<ProductPurchaseSummary?> GetPurchaseSummaryAsync(ReportQuery query) =>
        SummaryFailure != null ? Task.FromException<ProductPurchaseSummary?>(SummaryFailure) : Task.FromResult(Summary);
}

public class ProductReportTests
{
    private readonly FakeAnalytics _reports = new();
    private readonly FakeProductReports _products = new();

    private ProductSalesReportViewModel Sales() => new(_reports, _products, Stub<ISalesService>.Of(),
        Stub<IPurchaseService>.Of(), new FakeFinancialYears(), new FakeStoreService(),
        new FakeAuth(new UserInfo()), new FakePermissions(true), new NoopExporter());

    private ProductPurchaseReportViewModel Purchases() => new(_reports, _products, Stub<ISalesService>.Of(),
        Stub<IPurchaseService>.Of(), new FakeFinancialYears(), new FakeStoreService(),
        new FakeAuth(new UserInfo()), new FakePermissions(true), new NoopExporter());

    private static ProductSalesRow Sold(string id, string name, decimal qty, decimal revenue, decimal cost,
        string? code = null, string? barcode = null) => new()
    {
        ProductId = id, Name = name, Code = code, Barcode = barcode, QtySold = qty, Revenue = revenue, Cost = cost,
        Profit = revenue - cost,
    };

    private static ProductPurchaseRow Bought(string id, string name, decimal qty, decimal amount) => new()
    {
        ProductId = id, Name = name, QtyPurchased = qty, PurchaseAmount = amount, BillCount = 2, Source = "purchase",
    };

    private void TwoKurtas()
    {
        // Two products of the same name are told apart by code and barcode.
        _reports.Sales = new()
        {
            Sold("p1", "Kurta", 4, 3000, 2000, "K01", "8900000000011"),
            Sold("p2", "Kurta", 1, 1000, 1200, "K02", "8900000000028"),
            Sold("p3", "Saree", 2, 4000, 2500, "S01"),
        };
    }

    [Fact]
    public async Task Totals_ShareAndLoss_FollowTheRows()
    {
        TwoKurtas();
        var vm = Sales();
        await vm.InitAsync();

        Assert.Equal(new[] { "3", "7", "₹ 8,000", "₹ 5,700", "₹ 2,300", "28.8%" }, vm.Tiles.Select(t => t.Value));
        Assert.Equal("8,000", vm.Totals.Revenue);
        Assert.Equal("28.8", vm.Totals.Margin);
        Assert.Equal(new[] { 37.5m, 12.5m, 50m }, vm.Rows.Select(r => r.SharePct!.Value));
        Assert.True(vm.Rows[1].IsLoss);
        Assert.Equal("-", vm.Rows[1].MrpText);
    }

    [Fact]
    public async Task Search_FiltersWhileTyping_ByNameCodeOrBarcode_WithoutAskingTheServer()
    {
        TwoKurtas();
        var vm = Sales();
        await vm.InitAsync();
        var asked = _reports.Queries.Count;

        vm.SearchText = "kur";
        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal("4,000", vm.Totals.Revenue);
        Assert.Equal("2 of 3", vm.ProductsText);
        vm.SearchText = "k02";
        Assert.Equal("p2", Assert.Single(vm.Rows).ProductId);
        Assert.True(vm.Totals.IsLoss);
        vm.SearchText = "8900000000011";
        Assert.Equal("p1", Assert.Single(vm.Rows).ProductId);
        vm.SearchText = "nothing";
        Assert.True(vm.State.IsEmpty);

        Assert.Equal(asked, _reports.Queries.Count);
        Assert.All(_reports.Queries, q => Assert.Null(q.Search));
    }

    [Fact]
    public async Task Export_HoldsTheRowsTheSearchShows()
    {
        TwoKurtas();
        var vm = Sales();
        await vm.InitAsync();
        vm.SearchText = "saree";

        vm.BeginExport();
        var page = await vm.FetchExportPageAsync(1, 500, CancellationToken.None);

        Assert.Equal("p3", Assert.IsType<ProductSalesRow>(Assert.Single(page.Rows)).ProductId);
        Assert.Equal("Code", vm.ExportColumns[0].Header);
        Assert.Contains(vm.ExportColumns, c => c.Header == "Share");
    }

    [Fact]
    public async Task AFailedLoad_ShowsItsError_NotAnEmptyReport()
    {
        _reports.Failure = new HttpRequestException("You do not have access.");
        var vm = Sales();
        await vm.InitAsync();

        Assert.True(vm.State.HasError);
        Assert.False(vm.State.IsEmpty);
        Assert.Empty(vm.Tiles);
        Assert.Equal("You do not have access.", vm.State.ErrorMessage);
    }

    [Fact]
    public async Task Details_AreAskedWithTheListsFilters()
    {
        TwoKurtas();
        var vm = Sales();
        await vm.InitAsync();
        ProductDetailViewModel? detail = null;
        vm.DetailsRequested += d => detail = d;
        vm.SearchText = "saree";

        vm.ShowDetailsCommand.Execute(vm.Rows[0]);
        await detail!.LoadAsync();

        var (id, query) = Assert.Single(_products.Asked);
        Assert.Equal("p3", id);
        Assert.Null(query.Search);
        Assert.Equal(_reports.Queries.Last().From, query.From);
        Assert.Equal(_reports.Queries.Last().Scope, query.Scope);
    }

    [Fact]
    public async Task NoBillsButOpeningStock_SaysSo_AndShowsItOnClick()
    {
        _reports.Opening = new() { Bought("p1", "Kurta", 120, 45000) };
        _reports.Opening[0].Source = "opening";
        _products.Summary = new ProductPurchaseSummary { OpeningQty = 120, OpeningAmount = 45000 };
        var vm = Purchases();
        await vm.InitAsync();

        Assert.True(vm.HasSourceSwitch);
        Assert.Equal("No purchase bills in this period.\nYour stock was entered as Opening Stock (qty 120, value ₹ 45,000).",
            vm.OpeningHint.Replace('\u00a0', ' '));
        Assert.Null(_reports.Queries.Last().Source);

        await vm.SelectSourceCommand.ExecuteAsync("opening");
        Assert.False(vm.HasOpeningHint);
        Assert.Equal("opening", _reports.Queries.Last().Source);
        Assert.Equal("Opening stock", Assert.Single(vm.Rows).SourceText);
        Assert.False(vm.ShowSourceColumn);
        // Opening stock has no bills or suppliers to count.
        Assert.False(vm.ShowBillColumns);
        Assert.DoesNotContain(vm.Tiles, t => t.Caption == "Bill entries");

        await vm.SelectSourceCommand.ExecuteAsync("all");
        Assert.True(vm.ShowSourceColumn);
    }

    [Fact]
    public async Task OlderServer_HasNoSourceSwitchAndNoHint()
    {
        _products.Summary = null;
        var vm = Purchases();
        await vm.InitAsync();

        Assert.False(vm.HasSourceSwitch);
        Assert.False(vm.HasOpeningHint);
        Assert.Equal(string.Empty, vm.SummaryNote);
        Assert.True(vm.State.IsEmpty);
    }

    [Fact]
    public async Task SummaryFailure_IsShown_WhileTheListStays()
    {
        _reports.Purchases = new() { Bought("p1", "Kurta", 10, 2500) };
        _products.SummaryFailure = new HttpRequestException("Server returned 500.");
        var vm = Purchases();
        await vm.InitAsync();

        Assert.Single(vm.Rows);
        Assert.Contains("Server returned 500.", vm.SummaryNote);
        Assert.Equal(new[] { "1", "10", "₹ 2,500", "₹ 250", "2" }, vm.Tiles.Select(t => t.Value));
    }

    [Fact]
    public async Task DetailWindow_ShowsFiguresDaysAndGroups()
    {
        _products.Detail = () => Task.FromResult(new ProductDetail
        {
            Product = new() { Name = "Kurta", Code = "K01", Mrp = 999 },
            Totals = new() { QtySold = 6, Revenue = 5000, Cost = 3000, Profit = 2000, AvgMarginPct = 40, BillCount = 3 },
            ByStore = new() { new() { Name = "Warehouse", Qty = 6, Amount = 5000 } },
            ByDay = new()
            {
                new() { Date = new DateTime(2026, 12, 1), Qty = 2, Amount = 1600 },
                new() { Date = new DateTime(2026, 12, 2), Qty = 4, Amount = 3400 },
            },
        });
        var vm = new ProductDetailViewModel(true, "Kurta", "Period", () => _products.GetSalesDetailAsync("p1", new ReportQuery()),
            Stub<ISalesService>.Of(), Stub<IPurchaseService>.Of());
        await vm.LoadAsync();

        Assert.True(vm.IsLoaded);
        Assert.Equal("Code K01   ·   MRP ₹ 999", vm.InfoText);
        Assert.Equal("By store", vm.GroupTitle);
        Assert.Equal(new double[] { 100, 50 }, vm.Days.Select(d => d.Bar));
        Assert.Equal("02-12-2026", vm.Days[0].DateText);
    }

    [Fact]
    public async Task DetailWindow_OnAnOlderServer_ExplainsItself()
    {
        _products.Detail = () => Task.FromException<ProductDetail>(
            new ApiException("Route not found", HttpStatusCode.NotFound, null, null));
        var vm = new ProductDetailViewModel(true, "Kurta", "Period", () => _products.GetSalesDetailAsync("p1", new ReportQuery()),
            Stub<ISalesService>.Of(), Stub<IPurchaseService>.Of());
        await vm.LoadAsync();

        Assert.False(vm.IsLoaded);
        Assert.Contains("older server", vm.State.ErrorMessage);
    }

    [Fact]
    public async Task DetailWindow_OpensSalesAndPurchaseBills_ButNotOpeningEntries()
    {
        var asked = new List<string>();
        var sales = Stub<ISalesService>.Of((name, args) =>
        {
            asked.Add($"{name} {args[0]}");
            return Task.FromResult<SaleDetail?>(new SaleDetail());
        });
        var purchases = Stub<IPurchaseService>.Of((name, args) =>
        {
            asked.Add($"{name} {args[0]}");
            return Task.FromResult<PurchaseInvoice?>(null);
        });
        var vm = new ProductDetailViewModel(false, "Kurta", "Period", _products.Detail, sales, purchases);
        var shown = 0;
        vm.SaleBillRequested += _ => shown++;

        await vm.OpenBillCommand.ExecuteAsync(new ProductDetailBill { Id = "s1", Source = "sale" });
        await vm.OpenBillCommand.ExecuteAsync(new ProductDetailBill { Id = "u1", Source = "purchase" });
        Assert.Equal("Bill not found.", vm.BillMessage);
        await vm.OpenBillCommand.ExecuteAsync(new ProductDetailBill { Id = "o1", Source = "opening" });

        Assert.Equal(new[] { "GetDetailAsync s1", "GetByIdAsync u1" }, asked);
        Assert.Equal(1, shown);
        Assert.Contains("opening stock", vm.BillMessage);
    }

    // ── Service ──
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> Calls { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(answer(request));
        }

        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri("http://localhost/api/") };
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Service_RefusalsThrow_ForListsAndContacts_AndAnOldSummaryIsNull()
    {
        var refused = new Handler(_ => Json(HttpStatusCode.Forbidden, """{"success":false,"message":"Not allowed"}"""));
        var analytics = new ReportAnalyticsService(refused);
        var query = new ReportQuery();

        Assert.Equal("Not allowed", (await Assert.ThrowsAsync<ApiException>(() => analytics.GetProductSalesAsync(query))).Message);
        await Assert.ThrowsAsync<ApiException>(() => analytics.GetProductPurchaseAsync(query));
        await Assert.ThrowsAsync<ApiException>(() => analytics.GetPurchaseSummaryAsync(query));
        await Assert.ThrowsAsync<ApiException>(() => new CustomerContactsReportService(refused).GetContactsAsync(query));

        var old = new Handler(_ => Json(HttpStatusCode.NotFound, """{"success":false,"message":"Route not found"}"""));
        Assert.Null(await new ReportAnalyticsService(old).GetPurchaseSummaryAsync(query));
    }

    [Fact]
    public async Task Service_ReadsTheServersShapes()
    {
        var handler = new Handler(request => Json(HttpStatusCode.OK, request.RequestUri!.AbsolutePath.EndsWith("/p1")
            ? """
              {"success":true,"data":{"product":{"productId":"p1","name":"Kurta","code":"K01","barcode":"","mrp":999,"unit":"PCS"},
               "totals":{"qtyPurchased":5,"purchaseAmount":2000,"avgRate":400,"billCount":1,"supplierCount":1},
               "bySupplier":[{"supplierId":null,"name":"Opening stock","qty":5,"amount":2000,"billCount":0}],
               "byDay":[{"date":"2026-12-02","qty":5,"amount":2000}],
               "bills":[{"id":"o1","no":"7","date":"2026-12-02T04:30:00.000Z","party":"Opening stock","qty":5,"rate":400,"amount":2000,"source":"opening"}]}}
              """
            : """
              {"success":true,"data":[{"productId":"p1","name":"Kurta","code":"K01","barcode":"890","mrp":0,"sharePct":100,
               "qtyPurchased":5,"purchaseAmount":2000,"avgRate":400,"billCount":0,"supplierCount":0,"source":"opening"}]}
              """));
        var service = new ReportAnalyticsService(handler);
        var query = new ReportQuery { Source = "all", From = new DateTime(2026, 4, 1) };

        var row = Assert.Single(await service.GetProductPurchaseAsync(query));
        var detail = await service.GetPurchaseDetailAsync("p1", query);

        Assert.Equal("Opening stock", row.SourceText);
        Assert.Equal(100m, row.SharePct);
        Assert.Equal(new DateTime(2026, 12, 2), Assert.Single(detail.ByDay).Date);
        Assert.Equal("opening", Assert.Single(detail.Bills).Source);
        Assert.Equal(new[]
        {
            "/api/reports/product-purchase?dateFrom=2026-04-01&source=all",
            "/api/reports/product-purchase/p1?dateFrom=2026-04-01&source=all",
        }, handler.Calls);
    }
}
