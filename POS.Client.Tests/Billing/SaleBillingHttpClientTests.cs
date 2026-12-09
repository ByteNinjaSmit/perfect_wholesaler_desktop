using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using POS.Client.Models;
using POS.Client.Services;
using Xunit;

namespace POS.Client.Tests.Billing;

public class SaleBillingHttpClientTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string Body)> Calls { get; } = new();
        public string ResponseJson { get; set; } = "{\"success\":true,\"data\":{}}";
        /// <summary>Per-path override of <see cref="ResponseJson"/> (first matching suffix wins).</summary>
        public Dictionary<string, string> ResponseByPathSuffix { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Calls.Add((request.Method, request.RequestUri!.PathAndQuery, body));
            var json = ResponseByPathSuffix.FirstOrDefault(kv => request.RequestUri.AbsolutePath.EndsWith(kv.Key)).Value ?? ResponseJson;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class Factory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;
        public Factory(HttpMessageHandler handler) => _handler = handler;
        public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/api/") };
    }

    private static CreateSaleRequest Request() => new()
    {
        StoreId = null,               // warehouse bill: no store
        IsWholesale = null,           // forced by the server
        IsOnline = null,
        Customer = new SaleCustomerPayload { Name = "Ramesh", Mobile = "9876543210" },
    };

    [Fact]
    public async Task Warehouse_Create_PostsToWarehouseSales_WithoutStoreWarehouseOrWholesaleFlags()
    {
        var handler = new RecordingHandler();
        var svc = new WarehouseSalesService(new Factory(handler));

        await svc.CreateWithPayloadAsync(Request());

        var call = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("/api/warehouse-sales", call.Path);
        using var doc = JsonDocument.Parse(call.Body);
        Assert.False(doc.RootElement.TryGetProperty("storeId", out _));
        Assert.False(doc.RootElement.TryGetProperty("warehouseId", out _));
        Assert.False(doc.RootElement.TryGetProperty("isWholesale", out _));
        Assert.False(doc.RootElement.TryGetProperty("isOnline", out _));
        Assert.DoesNotContain("null", call.Body);              // Zod rejects JSON null
    }

    [Fact]
    public async Task Retail_Create_PostsToSales_AndSendsExplicitFalseFlags()
    {
        var handler = new RecordingHandler();
        var svc = new SalesService(new Factory(handler));
        var req = Request();
        req.StoreId = "st1";
        req.IsWholesale = false;
        req.IsOnline = false;

        await svc.CreateWithPayloadAsync(req);

        var call = Assert.Single(handler.Calls);
        Assert.Equal("/api/sales", call.Path);
        using var doc = JsonDocument.Parse(call.Body);
        Assert.Equal("st1", doc.RootElement.GetProperty("storeId").GetString());
        Assert.False(doc.RootElement.GetProperty("isWholesale").GetBoolean());
    }

    [Fact]
    public async Task Warehouse_Routes_UseTheWarehousePrefix()
    {
        var handler = new RecordingHandler();
        handler.ResponseByPathSuffix["next-billno"] = "{\"success\":true,\"data\":\"125\"}";
        handler.ResponseByPathSuffix["customer-lookup"] = "{\"success\":true,\"data\":null}";
        handler.ResponseByPathSuffix["warehouse-sales"] = "{\"success\":true,\"data\":[]}";
        var svc = new WarehouseSalesService(new Factory(handler));

        await svc.UpdateWithPayloadAsync("abc", Request());
        await svc.GetNextBillNoAsync();
        await svc.CancelAsync("abc");
        await svc.LookupCustomerByMobileAsync("9876543210");
        await svc.GetTodayListAsync("ignored-store-id");

        Assert.Equal("/api/warehouse-sales/abc", handler.Calls[0].Path);
        Assert.Equal(HttpMethod.Put, handler.Calls[0].Method);
        Assert.Equal("/api/warehouse-sales/next-billno", handler.Calls[1].Path);
        Assert.Equal("/api/warehouse-sales/abc/cancel", handler.Calls[2].Path);
        Assert.Equal("/api/warehouse-sales/customer-lookup?mobile=9876543210", handler.Calls[3].Path);
        Assert.StartsWith("/api/warehouse-sales?dateFrom=", handler.Calls[4].Path);
        Assert.DoesNotContain("storeId", handler.Calls[4].Path);   // warehouse list is never store-scoped
    }

    [Fact]
    public async Task Retail_TodayList_StillScopesByStore()
    {
        var handler = new RecordingHandler { ResponseJson = "{\"success\":true,\"data\":[]}" };
        await new SalesService(new Factory(handler)).GetTodayListAsync("st1");

        Assert.StartsWith("/api/sales?dateFrom=", handler.Calls[0].Path);
        Assert.Contains("&storeId=st1", handler.Calls[0].Path);
    }

    [Fact]
    public async Task Warehouse_Context_ParsesWarehouseAndNextBillNo()
    {
        var handler = new RecordingHandler
        {
            ResponseJson = "{\"success\":true,\"data\":{\"warehouse\":{\"id\":\"wh1\",\"name\":\"Main\"},\"nextBillNo\":\"125\"}}",
        };
        var ctx = await new WarehouseSalesService(new Factory(handler)).GetContextAsync();

        Assert.Equal("/api/warehouse-sales/context", handler.Calls[0].Path);
        Assert.Equal("wh1", ctx!.Warehouse!.Id);
        Assert.Equal("Main", ctx.Warehouse.Name);
        Assert.Equal("125", ctx.NextBillNo);
    }
}
