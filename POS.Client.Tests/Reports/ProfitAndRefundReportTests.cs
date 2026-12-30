using System.Net;
using System.Net.Http;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

/// <summary>Profit Report figures and cards, and opening a refund from the Sale Refund Report.</summary>
public class ProfitAndRefundReportTests
{
    private sealed class FakeProfit(ProfitSummary summary) : IProfitReportService
    {
        public Task<ProfitSummary> GetSummaryAsync(ReportQuery query) => Task.FromResult(summary);
        public Task<List<ProfitProductRow>> GetByProductAsync(ReportQuery query) =>
            Task.FromResult(new List<ProfitProductRow> { new() { Name = "Kurta", Profit = -5 } });
    }

    private static async Task<ProfitReportViewModel> Loaded(ProfitSummary summary)
    {
        var vm = new ProfitReportViewModel(new FakeProfit(summary), new FakeFinancialYears(), null!,
            new FakeAuth(null), new FakePermissions(isSuperAdmin: true), new NoopExporter());
        await vm.RefreshCommand.ExecuteAsync(null);
        return vm;
    }

    private static StoreProfit Store(string name, decimal revenue, decimal cost) => new()
    {
        Name = name, Revenue = revenue, Cost = cost, Profit = revenue - cost,
        MarginPct = revenue > 0 ? Math.Round((revenue - cost) / revenue * 100, 2) : 0,
    };

    [Fact]
    public async Task CompanyFigures_AreTheServersAndCardsAreTheLocationsOnly()
    {
        var vm = await Loaded(new ProfitSummary
        {
            Company = new ProfitFigure { Revenue = 1000, Cost = 700, Profit = 300, MarginPct = 30 },
            Warehouse = new WarehouseProfit { Name = "Warehouse", Revenue = 400, Cost = 300, Profit = 100, MarginPct = 25 },
            Stores = { Store("A", 600, 400) },
        });

        Assert.Equal((1000m, 700m, 300m, 30m, false),
            (vm.Totals.Revenue, vm.Totals.Cost, vm.Totals.ProfitAmount, vm.Totals.MarginPct, vm.Totals.IsLoss));
        Assert.Equal("Profit", vm.Totals.ProfitLabel);
        Assert.Equal(new[] { "Warehouse", "A" }, vm.Cards.Select(c => c.Title));
        Assert.True(vm.HasLocations);
        Assert.Equal(300m, vm.ResultTotal);
        // The export keeps the company section ahead of the locations.
        Assert.True(vm.HasProducts);
    }

    [Fact]
    public async Task WithoutACompanyFigure_TheShownStoresAreAddedUp_AndALossSaysSo()
    {
        var vm = await Loaded(new ProfitSummary { Stores = { Store("A", 100, 180), Store("B", 100, 40) } });
        Assert.Equal((200m, 220m, -20m, -10m), (vm.Totals.Revenue, vm.Totals.Cost, vm.Totals.Profit, vm.Totals.MarginPct));
        Assert.Equal(("Loss", 20m, true), (vm.Totals.ProfitLabel, vm.Totals.ProfitAmount, vm.Totals.IsLoss));
        Assert.Equal(-20m, vm.ResultTotal);
        Assert.True(new ProfitProductRow { Profit = -1 }.IsLoss);
    }

    [Fact]
    public async Task NoSalesAtAll_ShowsZeroAndNoCards()
    {
        var vm = await Loaded(new ProfitSummary());
        Assert.Equal((0m, 0m, 0m), (vm.Totals.Revenue, vm.Totals.Profit, vm.Totals.MarginPct));
        Assert.False(vm.HasLocations);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Urls { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Urls.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{ "success": true, "data": null }""", System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler) { BaseAddress = new Uri("http://localhost/api/") };
    }

    [Fact]
    public async Task ProfitRequests_CarryThePickedScope()
    {
        var handler = new RecordingHandler();
        var service = new ProfitReportService(new Factory(handler));

        await service.GetSummaryAsync(new ReportQuery { Scope = ReportScopes.Warehouse });
        await service.GetByProductAsync(new ReportQuery { Scope = ReportScopes.Store, StoreId = "s1" });

        Assert.Equal("/api/reports/profit/summary?scope=warehouse", handler.Urls[0]);
        Assert.Equal("/api/reports/profit/by-product?storeId=s1&scope=store", handler.Urls[1]);
    }

    private sealed class FakeRefunds : ISaleRefundService
    {
        public Func<string, Task<SaleRefundRecord?>> OnGet { get; init; } =
            id => Task.FromResult<SaleRefundRecord?>(new SaleRefundRecord { Id = id, ReferenceNumber = "full" });
        public List<string> Asked { get; } = new();
        public Task<SaleRefundRecord?> GetByIdAsync(string id) { Asked.Add(id); return OnGet(id); }
        public Task<PagedResponse<SaleRefundRecord>> ListAsync(string? storeId, string? startDate, string? endDate, int page, int limit) => throw new NotSupportedException();
        public Task<SaleRefundRecord?> CreateAsync(CreateSaleRefundRequest request) => throw new NotSupportedException();
        public Task<PagedResponse<SaleRefundRecord>> ListReportAsync(ReportQuery query) => throw new NotSupportedException();
        public Task<SaleRefundSummary?> GetSummaryAsync(ReportQuery query) => throw new NotSupportedException();
    }

    private static SaleRefundReportViewModel RefundReport(ISaleRefundService refunds) =>
        new(refunds, new FakeFinancialYears(), null!, new FakeAuth(null), new FakePermissions(isSuperAdmin: true), new NoopExporter());

    [Fact]
    public async Task ViewRefund_LoadsTheWholeRefundOfThatRow()
    {
        var service = new FakeRefunds();
        var vm = RefundReport(service);
        SaleRefundRecord? shown = null;
        vm.ViewRefundRequested += r => shown = r;

        await vm.ViewRefundCommand.ExecuteAsync(new SaleRefundRecord { Id = "f1" });

        Assert.Equal(new[] { "f1" }, service.Asked);
        Assert.Equal("full", shown?.ReferenceNumber);
        Assert.False(vm.IsBusy);
    }

    [Theory]
    [InlineData(true, "server is down")]
    [InlineData(false, "Sale refund not found.")]
    public async Task ViewRefund_WhenTheCallFails_SaysWhyAndOpensNothing(bool throws, string expected)
    {
        var vm = RefundReport(new FakeRefunds
        {
            OnGet = _ => throws ? throw new InvalidOperationException("server is down") : Task.FromResult<SaleRefundRecord?>(null),
        });
        var opened = false;
        vm.ViewRefundRequested += _ => opened = true;
        vm.SelectedRow = new SaleRefundRecord { Id = "f1" };

        await vm.ViewRefundCommand.ExecuteAsync(null);

        Assert.False(opened);
        Assert.Equal(expected, vm.ErrorMessage);
        Assert.False(vm.IsBusy);
    }
}
