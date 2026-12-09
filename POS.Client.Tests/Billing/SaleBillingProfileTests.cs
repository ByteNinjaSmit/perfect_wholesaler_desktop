using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Billing;
using Xunit;

namespace POS.Client.Tests.Billing;

internal class FakeBillingApi : ISaleBillingApi
{
    public Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request) => throw new NotSupportedException();
    public Task<SaleDetail?> GetDetailAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<SaleInvoice>> CancelAsync(string id) => throw new NotSupportedException();
    public Task<string> GetNextBillNoAsync() => Task.FromResult("1");
    public Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile) => Task.FromResult<SaleCustomerLookup?>(null);
    public Task<SalesmanLookupResult?> LookupSalesmanAsync(string code, string? storeId = null) => Task.FromResult<SalesmanLookupResult?>(null);
    public Task<List<SaleInvoice>> GetTodayListAsync(string? locationId = null) => Task.FromResult(new List<SaleInvoice>());
}

internal sealed class FakeLocationSource : IBillingLocationSource
{
    public Task<BillingLocations> LoadAsync() => Task.FromResult(new BillingLocations(Array.Empty<Store>(), null, false, false, null));
    public Task<StoreProductLookup?> FindByBarcodeAsync(string locationId, string code, CancellationToken ct = default) => Task.FromResult<StoreProductLookup?>(null);
    public Task<List<StoreProductLookup>> SearchAsync(string locationId, string query, int limit, CancellationToken ct = default) => Task.FromResult(new List<StoreProductLookup>());
    public string? ScopeStoreId(string? locationId) => locationId;
}

internal sealed class FakeWarehouseSalesApi : FakeBillingApi, IWarehouseSalesService
{
    public WarehouseSaleContext? Context { get; set; }
    public Task<WarehouseSaleContext?> GetContextAsync() => Task.FromResult(Context);
    public Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request) => throw new NotSupportedException();
    public Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<WarehouseAccountsReport> GetAccountsAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<WhatsAppResendResult> ResendWhatsAppReceiptAsync(string id) => throw new NotSupportedException();
}

public class SaleBillingProfileTests
{
    private static SaleBillingProfile Retail() => SaleBillingProfiles.Retail(new FakeBillingApi(), new FakeLocationSource());
    private static SaleBillingProfile Warehouse() => SaleBillingProfiles.Warehouse(new FakeBillingApi(), new FakeLocationSource());

    // ── Retail: exactly as before ───────────────────────────────────

    [Fact]
    public void Retail_KeepsGate_RetailRate_OptionalCustomer()
    {
        var p = Retail();
        Assert.Equal(SaleBillingModes.RetailTitle, p.Title);
        Assert.Equal(AppModules.Sales, p.ModuleKey);
        Assert.True(p.UsesCashSessionGate);
        Assert.False(p.UsesWholesaleRate);
        Assert.False(p.RequiresNamedCustomer);
        Assert.False(p.RejectZeroRate);
        Assert.False(p.IsWarehouse);
        Assert.True(p.ShowSalesman);
        Assert.Null(p.AccountFilter);
    }

    // ── Warehouse: wholesale, mandatory customer, no gate ───────────

    [Fact]
    public void Warehouse_NoGate_WholesaleRate_MandatoryCustomer_RejectsZeroRate()
    {
        var p = Warehouse();
        Assert.Equal(SaleBillingModes.WarehouseTitle, p.Title);
        Assert.Equal(AppModules.WarehouseSales, p.ModuleKey);
        Assert.False(p.UsesCashSessionGate);
        Assert.True(p.UsesWholesaleRate);
        Assert.True(p.RequiresNamedCustomer);
        Assert.True(p.RejectZeroRate);
        Assert.True(p.IsWarehouse);
        Assert.Equal(SaleBillingModes.WarehouseNavKey, p.NavKey);
    }

    [Fact]
    public void PickRate_FollowsThePolicy_WithNoFallback()
    {
        Assert.Equal(100m, Retail().PickRate(retailRate: 100m, wholesaleRate: 80m));
        Assert.Equal(80m, Warehouse().PickRate(retailRate: 100m, wholesaleRate: 80m));
        // No wholesale rate configured → 0 (the screen blocks the line), never the retail rate.
        Assert.Equal(0m, Warehouse().PickRate(retailRate: 100m, wholesaleRate: 0m));
    }

    [Fact]
    public void Warehouse_AccountFilter_KeepsOnlyCompanyAccounts()
    {
        var company = new Account { Id = "c1", Type = "cash", Name = "HO Cash" };
        var storeAcc = new Account { Id = "s1", Type = "cash", Name = "Store Cash", Store = new PopulatedRef { Id = "st1", Name = "Store 1" } };
        var loaded = new LookupResult<List<Account>>(new List<Account> { company, storeAcc }, FromCache: true, CachedAtUtc: DateTime.UtcNow);

        var filtered = Warehouse().FilterAccounts(loaded);

        Assert.Equal(new[] { "c1" }, filtered.Value.Select(a => a.Id));
        Assert.True(filtered.FromCache);                       // cache flag survives the filter
        Assert.Same(loaded, Retail().FilterAccounts(loaded));  // retail: untouched
    }

    // ── Scope lock ──────────────────────────────────────────────────

    [Fact]
    public async Task WarehouseLocation_IsOneLockedWarehouse_WithNoStoreScope()
    {
        var api = new FakeWarehouseSalesApi
        {
            Context = new WarehouseSaleContext
            {
                Warehouse = new WarehouseSaleContextWarehouse { Id = "wh1", Name = "Main Warehouse" },
                NextBillNo = "125",
            },
        };
        var source = new WarehouseLocationSource(api, null!, null!);

        var locations = await source.LoadAsync();

        var only = Assert.Single(locations.Items);
        Assert.Equal("Main Warehouse", only.Name);
        Assert.Same(only, locations.Selected);
        Assert.False(locations.Editable);                // combo locked
        Assert.False(locations.FirmMemoryEnabled);       // nothing remembered
        Assert.Null(source.ScopeStoreId("wh1"));         // company level: no storeId anywhere
    }

    [Fact]
    public async Task WarehouseLocation_WithoutContext_OffersNothingToBillFrom()
    {
        var source = new WarehouseLocationSource(new FakeWarehouseSalesApi { Context = null }, null!, null!);
        var locations = await source.LoadAsync();
        Assert.Empty(locations.Items);
        Assert.Null(locations.Selected);
    }

    [Fact]
    public void RetailScope_IsTheSelectedStore()
        => Assert.Equal("st1", new FakeLocationSource().ScopeStoreId("st1"));
}
