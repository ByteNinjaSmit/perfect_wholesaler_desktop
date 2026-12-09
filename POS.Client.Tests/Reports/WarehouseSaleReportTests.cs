using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class WarehouseSaleReportTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // ── DTO deserialisation ─────────────────────────────────────────────

    [Fact]
    public void Accounts_report_deserialises_customer_groups_with_account_split()
    {
        const string json = """
        { "success": true, "message": "ok", "data": {
          "totals": { "bills": 3, "sales": 3000, "received": 1800, "outstanding": 1200,
                      "cashReceived": 800, "bankReceived": 500, "upiReceived": 500 },
          "groups": [ {
            "groupId": "9876543210", "groupName": "Ramesh Traders", "bills": 3, "sales": 3000, "received": 1800, "outstanding": 1200,
            "lastBillDate": "2026-12-02T08:00:00Z", "lastPaymentDate": null,
            "byAccount": [
              { "accountId": "a1", "accountName": "HDFC", "accountType": "bank", "method": "bank", "amount": 500, "payments": 1 },
              { "accountId": null, "accountName": "Cash (default)", "accountType": "cash", "method": "cash", "amount": 800, "payments": 2 },
              { "accountId": "a3", "accountName": "GPay", "accountType": "upi", "method": "upi", "amount": 500, "payments": 1 } ] } ] } }
        """;
        var report = JsonSerializer.Deserialize<ApiResponse<WarehouseAccountsReport>>(json, Web)!.Data!;

        Assert.Equal(800m, report.Totals.CashReceived);
        var group = Assert.Single(report.Groups);
        Assert.Equal("9876543210", group.GroupId);
        Assert.Equal("9876543210", group.GroupKey);
        Assert.Equal("Ramesh Traders", group.DisplayName);
        Assert.True(group.HasOutstanding);
        Assert.NotNull(group.LastBillDate);
        Assert.Null(group.LastPaymentDate);
        Assert.Equal(3, group.ByAccount.Count);
        Assert.Equal(800m, group.CashReceived);
        Assert.Equal(500m, group.BankReceived);
        Assert.Equal(500m, group.UpiReceived);
        Assert.True(string.IsNullOrEmpty(group.ByAccount[1].AccountId));       // unlinked legacy bucket
        Assert.Equal(44.4m, group.ByAccount[1].PercentOfReceived);              // 800 of 1800
    }

    [Fact]
    public void Group_without_a_name_shows_its_key()
    {
        var group = JsonSerializer.Deserialize<WarehouseCustomerAccount>("""{ "groupId": "walk-in:abc", "groupName": "" }""", Web)!;
        Assert.Equal("walk-in:abc", group.DisplayName);
    }

    [Fact]
    public void Sale_detail_parses_payment_legs_with_kind_labels()
    {
        const string json = """
        { "success": true, "data": { "_id": "s1", "billNo": "42", "paymentLegs": [
            { "date": "2026-12-01T10:00:00Z", "method": "cash", "accountId": "a1", "accountName": "Cash", "accountType": "cash", "amount": 300, "kind": "at-bill" },
            { "date": "2026-12-05T10:00:00Z", "method": "upi", "accountId": null, "accountName": "GPay", "accountType": "upi", "amount": 200, "kind": "settlement" } ] } }
        """;
        var detail = JsonSerializer.Deserialize<ApiResponse<SaleDetail>>(json, Web)!.Data!;

        Assert.Equal(2, detail.PaymentLegs.Count);
        Assert.Equal(FranchisePaymentLegKinds.AtBillLabel, detail.PaymentLegs[0].KindLabel);
        Assert.Equal(FranchisePaymentLegKinds.SettlementLabel, detail.PaymentLegs[1].KindLabel);
        Assert.Equal("UPI", detail.PaymentLegs[1].AccountTypeLabel);
        Assert.Equal(200m, detail.PaymentLegs[1].Amount);
    }

    [Fact]
    public void Summary_deserialises()
    {
        const string json = """{ "success": true, "data": { "totalBills": 7, "totalRevenue": 9000, "totalPaid": 6000, "totalUnpaid": 3000, "cash": 4000, "upi": 2000, "credit": 3000 } }""";
        var s = JsonSerializer.Deserialize<ApiResponse<SalesReportSummary>>(json, Web)!.Data!;
        Assert.Equal(7, s.TotalBills);
        Assert.Equal(3000m, s.TotalUnpaid);
        Assert.Equal(6000m, s.TotalPaid);
    }

    // ── Due calculation / row labels ────────────────────────────────────

    private static SaleInvoice Bill(string status, decimal total, decimal paid, decimal exchangeDue = 0m, string type = "invoice") => new()
    {
        Status = status, BillType = type, GrandTotal = total, PaidAmount = paid, ExchangeDueAmount = exchangeDue,
    };

    [Theory]
    [InlineData("confirmed", 1000, 400, 0, 600)]
    [InlineData("confirmed", 1000, 1000, 0, 0)]
    [InlineData("confirmed", 1000, 1200, 0, 0)]      // over-paid never negative
    [InlineData("confirmed", 1000, 800, 150, 350)]   // exchange difference still owed on the bill
    [InlineData("cancelled", 1000, 0, 0, 0)]         // nothing owed on a cancelled bill
    [InlineData("draft", 1000, 0, 0, 0)]             // nor on a held bill
    public void BillDue_counts_only_live_bills(string status, double total, double paid, double exchange, double expected)
    {
        var bill = Bill(status, (decimal)total, (decimal)paid, (decimal)exchange);
        Assert.Equal((decimal)expected, bill.BillDue);
        Assert.Equal(expected > 0, bill.HasDue);
    }

    [Fact]
    public void Customer_label_joins_name_and_mobile_and_hides_walk_in()
    {
        Assert.Equal("Ramesh  ·  9876543210", new SaleInvoice { CustomerEnglishName = "Ramesh", CustomerMobile = "9876543210" }.CustomerLabel);
        Assert.Equal("9876543210", new SaleInvoice { CustomerEnglishName = "Walk-in", CustomerMobile = "9876543210" }.CustomerLabel);
        Assert.Equal("Ramesh", new SaleInvoice { CustomerEnglishName = "Ramesh" }.CustomerLabel);
        Assert.Equal(string.Empty, new SaleInvoice().CustomerLabel);
    }

    // ── Query building ──────────────────────────────────────────────────

    [Fact]
    public void Query_string_maps_status_payment_status_type_and_dates_without_store()
    {
        var query = new ReportQuery
        {
            From = new DateTime(2026, 12, 1), To = new DateTime(2026, 12, 9),
            Search = "ram kumar", Status = "confirmed", BillType = "invoice", PaymentStatus = "pending",
            PaymentMethod = null, StoreId = null, Page = 2, PageSize = 25,
        };
        var url = "warehouse-sales".AppendCommonFilters(query, "dateFrom", "dateTo");

        Assert.Equal("warehouse-sales?page=2&limit=25&dateFrom=2026-12-01&dateTo=2026-12-09&search=ram%20kumar&status=confirmed&billType=invoice&paymentStatus=pending", url);
        Assert.DoesNotContain("storeId", url);
        Assert.DoesNotContain("paymentMethod", url);
    }

    [Fact]
    public void Query_string_omits_empty_filters_and_open_dates()
    {
        var url = "warehouse-sales".AppendCommonFilters(new ReportQuery { Status = "", PaymentStatus = " " }, "dateFrom", "dateTo");
        Assert.Equal("warehouse-sales?page=1&limit=50", url);
    }

    // ── Report HTTP (route prefix + financial-year header) ──────────────

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(string Path, string? FyHeader)> Calls { get; } = new();
        public Dictionary<string, string> ResponseByPathSuffix { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            request.Headers.TryGetValues(ReportHttp.FinancialYearHeader, out var fy);
            Calls.Add((request.RequestUri!.PathAndQuery, fy?.FirstOrDefault()));
            var json = ResponseByPathSuffix.FirstOrDefault(kv => request.RequestUri.AbsolutePath.EndsWith(kv.Key)).Value
                       ?? "{\"success\":true,\"data\":{}}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/api/") };
    }

    [Fact]
    public async Task Warehouse_report_calls_hit_warehouse_sales_routes_with_the_financial_year_header()
    {
        var handler = new RecordingHandler();
        handler.ResponseByPathSuffix["/summary"] = """{"success":true,"data":{"totalBills":2,"totalRevenue":500,"totalPaid":200,"totalUnpaid":300}}""";
        handler.ResponseByPathSuffix["/accounts"] = """{"success":true,"data":{"totals":{"bills":2},"groups":[{"groupId":"g1","groupName":"A"}]}}""";
        handler.ResponseByPathSuffix["/warehouse-sales"] = """{"success":true,"data":[{"_id":"b1","billNo":"1"}],"pagination":{"page":1,"limit":50,"total":1}}""";
        var svc = new WarehouseSalesService(new Factory(handler));
        var query = new ReportQuery { FinancialYearId = "fy1", PaymentStatus = "pending", Status = "confirmed" };

        var list = await svc.GetReportAsync(query);
        var summary = await svc.GetSummaryAsync(query);
        var accounts = await svc.GetAccountsAsync(query);

        Assert.Equal(new[]
        {
            "/api/warehouse-sales?page=1&limit=50&status=confirmed&paymentStatus=pending",
            "/api/warehouse-sales/summary?page=1&limit=50&status=confirmed&paymentStatus=pending",
            "/api/warehouse-sales/accounts?page=1&limit=50&status=confirmed&paymentStatus=pending",
        }, handler.Calls.Select(c => c.Path).ToArray());
        Assert.All(handler.Calls, c => Assert.Equal("fy1", c.FyHeader));
        Assert.Single(list.Items);
        Assert.Equal(1, list.TotalCount);
        Assert.Equal(2, summary.TotalBills);
        Assert.Equal("A", Assert.Single(accounts.Groups).DisplayName);
    }

    [Fact]
    public async Task Retail_report_still_uses_the_sales_routes()
    {
        var handler = new RecordingHandler();
        handler.ResponseByPathSuffix["/sales"] = """{"success":true,"data":[],"pagination":{"page":1,"limit":50,"total":0}}""";
        await new SalesService(new Factory(handler)).GetReportAsync(new ReportQuery());
        await new SalesService(new Factory(handler)).GetSummaryAsync(new ReportQuery());
        Assert.Equal(new[] { "/api/sales?page=1&limit=50", "/api/sales/summary?page=1&limit=50" }, handler.Calls.Select(c => c.Path).ToArray());
    }

    // ── Customer bill matching (Receive from the Customer Accounts tab) ─

    [Theory]
    [InlineData("9876543210", true)]
    [InlineData("98765", false)]
    [InlineData("walk-in:abc", false)]
    [InlineData("", false)]
    public void Mobile_key_detection(string key, bool expected) => Assert.Equal(expected, WarehouseCustomerBills.IsMobileKey(key));

    [Fact]
    public void Oldest_unpaid_bill_of_the_customer_is_picked()
    {
        var group = new WarehouseCustomerAccount { GroupId = "9876543210", GroupName = "Ramesh" };
        var bills = new[]
        {
            new SaleInvoice { Id = "new",   BillDate = new DateTime(2026, 12, 8), CustomerMobile = "+91 98765 43210", GrandTotal = 100, PaidAmount = 0 },
            new SaleInvoice { Id = "old",   BillDate = new DateTime(2026, 12, 2), CustomerMobile = "9876543210",      GrandTotal = 100, PaidAmount = 40 },
            new SaleInvoice { Id = "paid",  BillDate = new DateTime(2026, 12, 1), CustomerMobile = "9876543210",      GrandTotal = 100, PaidAmount = 100 },
            new SaleInvoice { Id = "other", BillDate = new DateTime(2026, 11, 1), CustomerMobile = "9000000000",      GrandTotal = 100, PaidAmount = 0 },
            new SaleInvoice { Id = "void",  BillDate = new DateTime(2026, 11, 2), CustomerMobile = "9876543210",      GrandTotal = 100, PaidAmount = 0, Status = "cancelled" },
        };
        Assert.Equal("old", WarehouseCustomerBills.OldestUnpaid(bills, group)?.Id);
        Assert.Equal("9876543210", WarehouseCustomerBills.SearchTerm(group));
    }

    [Fact]
    public void Customer_without_mobile_matches_by_name()
    {
        var group = new WarehouseCustomerAccount { GroupId = "64f0c1", GroupName = "Suresh" };
        var bills = new[]
        {
            new SaleInvoice { Id = "a", CustomerEnglishName = "suresh", GrandTotal = 50 },
            new SaleInvoice { Id = "b", CustomerEnglishName = "Mahesh", GrandTotal = 50 },
        };
        Assert.Equal("a", WarehouseCustomerBills.OldestUnpaid(bills, group)?.Id);
        Assert.Equal("Suresh", WarehouseCustomerBills.SearchTerm(group));
        Assert.Null(WarehouseCustomerBills.OldestUnpaid(Array.Empty<SaleInvoice>(), group));
    }

    [Fact]
    public async Task Oldest_unpaid_bill_is_found_even_when_it_sits_on_a_later_page()
    {
        var group = new WarehouseCustomerAccount { GroupId = "9876543210", GroupName = "Ramesh" };
        var pages = new[]
        {
            new[] { new SaleInvoice { Id = "p1-new", BillDate = new DateTime(2026, 12, 8), CustomerMobile = "9876543210", GrandTotal = 100 } },
            new[] { new SaleInvoice { Id = "p2-mid", BillDate = new DateTime(2026, 11, 20), CustomerMobile = "9876543210", GrandTotal = 100 } },
            new[] { new SaleInvoice { Id = "p3-oldest", BillDate = new DateTime(2026, 10, 3), CustomerMobile = "9876543210", GrandTotal = 100 } },
        };
        var requested = new List<int>();

        var oldest = await WarehouseCustomerBills.FindOldestUnpaidAsync(page =>
        {
            requested.Add(page);
            return Task.FromResult(new PagedResponse<SaleInvoice>
            {
                Items = pages[page - 1].ToList(), TotalCount = 3, Page = page, PageSize = 1,
            });
        }, group);

        Assert.Equal("p3-oldest", oldest?.Id);
        Assert.Equal(new[] { 1, 2, 3 }, requested);
    }

    [Fact]
    public async Task Oldest_unpaid_lookup_stops_after_the_last_page_and_returns_null_when_nothing_is_owed()
    {
        var group = new WarehouseCustomerAccount { GroupId = "9876543210", GroupName = "Ramesh" };
        var calls = 0;
        var oldest = await WarehouseCustomerBills.FindOldestUnpaidAsync(page =>
        {
            calls++;
            return Task.FromResult(new PagedResponse<SaleInvoice> { Items = new(), TotalCount = 0, Page = page, PageSize = 200 });
        }, group);

        Assert.Null(oldest);
        Assert.Equal(1, calls);
    }

    // ── Shared state helpers ────────────────────────────────────────────

    [Fact]
    public async Task Payment_legs_state_loads_clears_and_reports_full_credit()
    {
        var state = new BillPaymentLegsState();
        Assert.Equal(BillPaymentLegsState.SelectBillHint, state.Message);

        var withLegs = new SaleDetail { PaymentLegs = { new FranchisePaymentLeg { Amount = 10 }, new FranchisePaymentLeg { Amount = 5 } } };
        await state.LoadAsync("b1", _ => Task.FromResult<SaleDetail?>(withLegs));
        Assert.Equal(2, state.Legs.Count);
        Assert.Equal(string.Empty, state.Message);
        Assert.False(state.IsLoading);

        await state.LoadAsync("b2", _ => Task.FromResult<SaleDetail?>(new SaleDetail()));
        Assert.Empty(state.Legs);
        Assert.Equal(BillPaymentLegsState.NoPaymentsMessage, state.Message);

        await state.LoadAsync(null, _ => throw new InvalidOperationException("must not fetch"));
        Assert.Equal(BillPaymentLegsState.SelectBillHint, state.Message);
    }

    [Fact]
    public async Task Payment_legs_state_reports_a_load_failure_inline_and_a_newer_load_wins()
    {
        var state = new BillPaymentLegsState();
        await state.LoadAsync("b1", _ => throw new InvalidOperationException("boom"));
        Assert.Equal(BillPaymentLegsState.LoadFailedPrefix + "boom", state.Message);
        Assert.False(state.IsLoading);

        var slow = new TaskCompletionSource<SaleDetail?>();
        var first = state.LoadAsync("slow", _ => slow.Task);
        var fast = new SaleDetail { PaymentLegs = { new FranchisePaymentLeg { Amount = 1 } } };
        await state.LoadAsync("fast", _ => Task.FromResult<SaleDetail?>(fast));
        slow.SetResult(new SaleDetail { PaymentLegs = { new FranchisePaymentLeg { Amount = 1 }, new FranchisePaymentLeg { Amount = 2 } } });
        await first;

        Assert.Single(state.Legs);   // the cancelled slow load never overwrote the newer selection
    }

    [Fact]
    public void Accounts_state_keeps_selection_across_reloads_and_reports_failures_inline()
    {
        var state = new BillAccountsState<WarehouseCustomerAccount>();
        Assert.True(state.ShowNoGroups);

        state.Apply(new FranchiseAccountTotals { Bills = 2 },
            new[] { new WarehouseCustomerAccount { GroupId = "g1", GroupName = "A" }, new WarehouseCustomerAccount { GroupId = "g2", GroupName = "B" } });
        Assert.False(state.ShowNoGroups);
        state.Selected = state.Groups[1];
        Assert.True(state.HasSelected);
        Assert.True(state.SelectedHasNoReceipts);

        state.Apply(new FranchiseAccountTotals(), new[] { new WarehouseCustomerAccount { GroupId = "g2", GroupName = "B" } });
        Assert.Equal("g2", state.Selected?.GroupKey);

        state.Fail("accounts failed");
        Assert.True(state.HasError);
        Assert.False(state.ShowNoGroups);
        Assert.Empty(state.Groups);
        Assert.Null(state.Selected);
    }

    [Fact]
    public void Franchise_branch_and_warehouse_customer_share_the_account_row_behaviour()
    {
        AccountGroupRow branch = new FranchiseBranchAccount { StoreId = "s1", StoreName = "Pune" };
        AccountGroupRow customer = new WarehouseCustomerAccount { GroupId = "m1", GroupName = "Ramesh" };
        Assert.Equal(("s1", "Pune"), (branch.GroupKey, branch.DisplayName));
        Assert.Equal(("m1", "Ramesh"), (customer.GroupKey, customer.DisplayName));
    }

    // ── Date presets ────────────────────────────────────────────────────

    [Fact]
    public void Report_date_chips_exclude_custom_and_all_time_and_resolve_like_the_shared_presets()
    {
        Assert.DoesNotContain(ReportDatePresets.Options, o => o.Preset is DateRangePreset.Custom or DateRangePreset.AllTime);
        var today = new DateTime(2026, 12, 9);
        Assert.Equal(new DateRange(today, today), ReportDatePresets.Resolve(DateRangePreset.Today, today));
        Assert.Equal(new DateRange(new DateTime(2026, 12, 1), today), ReportDatePresets.Resolve(DateRangePreset.ThisMonth, today));
        Assert.Null(ReportDatePresets.Resolve(DateRangePreset.AllTime, today));
    }

    // ── View model wiring ───────────────────────────────────────────────

    internal sealed class StubAuth(UserInfo? user) : IAuthService
    {
        public UserInfo? CurrentUser { get; } = user;
        public bool IsAuthenticated => CurrentUser != null;
        public string? Token => "t";
        public event EventHandler<UserInfo?>? AuthStateChanged { add { } remove { } }
        public event EventHandler? SessionExpired { add { } remove { } }
        public Task<AuthResponse> LoginAsync(LoginRequest request) => throw new NotSupportedException();
        public Task<bool> RefreshTokenAsync(string? failedToken = null) => throw new NotSupportedException();
        public Task<bool> TryRestoreSessionAsync() => throw new NotSupportedException();
        public void Logout() { }
    }

    internal sealed class FakeFinancialYears : IFinancialYearService
    {
        public Task<List<FinancialYear>> GetAllAsync() => Task.FromResult(new List<FinancialYear>
        {
            new() { Id = "fy1", Name = "2026-27", StartDate = new DateTime(2026, 4, 1), EndDate = new DateTime(2027, 3, 31), IsCurrent = true },
        });
    }

    internal sealed class ThrowingStores : IStoreService
    {
        public Task<List<Store>> GetAllAsync() => throw new InvalidOperationException("store list must not be loaded");
        public Task<List<Store>> GetAllAsync(CancellationToken ct) => throw new InvalidOperationException("store list must not be loaded");
        public Task<PagedResponse<Store>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null) => throw new NotSupportedException();
        public Task<ApiResponse<Store>> CreateAsync(StoreRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<Store>> UpdateAsync(string id, StoreRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<Store>> SetActiveAsync(string id, bool isActive) => throw new NotSupportedException();
    }

    internal sealed class NoExport : ITabularExportService
    {
        public Task<ExportOutcome> ExportAsync(IExportableList source, ExportFileType type, IProgress<ExportProgress>? progress = null, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    internal sealed class FakeWarehouseApi : IWarehouseSalesService
    {
        public List<ReportQuery> ListQueries { get; } = new();
        public List<ReportQuery> AccountQueries { get; } = new();
        public Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query)
        {
            ListQueries.Add(query.Clone());
            return Task.FromResult(new PagedResponse<SaleInvoice>
            {
                Items = { new SaleInvoice { Id = "b1", BillNo = "1", GrandTotal = 1000, PaidAmount = 400 }, new SaleInvoice { Id = "b2", BillNo = "2", GrandTotal = 500, Status = "cancelled" } },
                TotalCount = 2, Page = 1, PageSize = 50,
            });
        }
        public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => Task.FromResult(new SalesReportSummary { TotalBills = 2, TotalRevenue = 1000 });
        public Task<WarehouseAccountsReport> GetAccountsAsync(ReportQuery query)
        {
            AccountQueries.Add(query.Clone());
            return Task.FromResult(new WarehouseAccountsReport
            {
                Totals = new FranchiseAccountTotals { CashReceived = 400 },
                Groups = { new WarehouseCustomerAccount { GroupId = "g1", GroupName = "A" } },
            });
        }
        public Task<WarehouseSaleContext?> GetContextAsync() =>
            Task.FromResult<WarehouseSaleContext?>(new WarehouseSaleContext { Warehouse = new WarehouseSaleContextWarehouse { Id = "w1", Name = "Main Warehouse" } });
        public Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request) => throw new NotSupportedException();
        public Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request) => throw new NotSupportedException();
        public Task<SaleDetail?> GetDetailAsync(string id) => Task.FromResult<SaleDetail?>(new SaleDetail { Id = id });
        public List<string> Cancelled { get; } = new();
        public List<string> WhatsAppSent { get; } = new();
        public Task<ApiResponse<SaleInvoice>> CancelAsync(string id)
        {
            Cancelled.Add(id);
            return Task.FromResult(new ApiResponse<SaleInvoice> { Success = true });
        }
        public Task<WhatsAppResendResult> ResendWhatsAppReceiptAsync(string id)
        {
            WhatsAppSent.Add(id);
            return Task.FromResult(new WhatsAppResendResult(true, "sent"));
        }
        public Task<string> GetNextBillNoAsync() => throw new NotSupportedException();
        public Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile) => throw new NotSupportedException();
        public Task<SalesmanLookupResult?> LookupSalesmanAsync(string code, string? storeId = null) => throw new NotSupportedException();
        public Task<List<SaleInvoice>> GetTodayListAsync(string? locationId = null) => throw new NotSupportedException();
    }

    internal static UserInfo Central(bool readOnly = true) => new()
    {
        Role = "warehouse_operator",
        Permissions = { new ModulePermission { Module = AppModules.WarehouseSales, Read = true, Create = !readOnly, Update = !readOnly } },
    };

    internal static WarehouseSaleReportViewModel CreateVm(FakeWarehouseApi api, UserInfo user)
    {
        var auth = new StubAuth(user);
        return new WarehouseSaleReportViewModel(api, new Billing.FakeCashBankService(), new FakeFinancialYears(),
            new ThrowingStores(), auth, new PermissionService(auth), new NoExport());
    }

    [Fact]
    public async Task Init_loads_bills_summary_and_accounts_without_a_store_filter()
    {
        var api = new FakeWarehouseApi();
        var vm = CreateVm(api, new UserInfo { Role = "super_admin" });   // super admin: still never store-scoped here

        vm.SelectedPaymentStatus = vm.PaymentStatusOptions.First(o => o.Value == "pending");
        vm.SelectedStatus = vm.StatusOptions.First(o => o.Value == "confirmed");
        await vm.InitAsync();

        var query = Assert.Single(api.ListQueries);
        Assert.Null(query.StoreId);
        Assert.Null(query.PaymentMethod);
        Assert.Null(query.Scope);
        Assert.Equal("pending", query.PaymentStatus);
        Assert.Equal("confirmed", query.Status);
        Assert.Equal("fy1", query.FinancialYearId);
        Assert.Equal(new DateTime(2026, 4, 1), query.From);

        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal(1000m, vm.ResultTotal);                      // the cancelled bill adds nothing
        Assert.Equal(2, vm.Summary.TotalBills);
        Assert.Equal(400m, vm.Accounts.Totals.CashReceived);
        Assert.Single(vm.Accounts.Groups);
        Assert.False(vm.ShowScopePicker);                         // no store picker on a head-office report
        Assert.False(vm.ShowStoreColumn);
        Assert.Equal("Main Warehouse", vm.LockedStoreName);
        Assert.Equal(WarehouseReportConstants.ScopeCaption, vm.ScopeBadgeCaption);
    }

    [Fact]
    public async Task Tabs_switch_the_export_to_customer_accounts_columns()
    {
        var vm = CreateVm(new FakeWarehouseApi(), Central());
        await vm.InitAsync();
        Assert.Equal(WarehouseReportConstants.BillsExportTitle, vm.ExportTitle);
        Assert.Contains(vm.ExportColumns, c => c.Header == "Due");

        vm.ShowCustomerAccountsTabCommand.Execute(null);

        Assert.Equal(WarehouseReportConstants.CustomerAccountsExportTitle, vm.ExportTitle);
        Assert.Contains(vm.ExportColumns, c => c.Header == "Cash Received");
        Assert.Contains(vm.ExportColumns, c => c.Header == "UPI Received");
        Assert.False(vm.ShowBills);
    }

    [Fact]
    public async Task Selecting_a_bill_loads_its_payments_strip()
    {
        var vm = CreateVm(new FakeWarehouseApi(), Central());
        await vm.InitAsync();

        vm.SelectedRow = vm.Rows[0];
        await Task.Delay(50);

        Assert.Equal(BillPaymentLegsState.NoPaymentsMessage, vm.Payments.Message);   // the fake detail has no legs
    }

    [Fact]
    public void Filter_bar_flags_match_the_server_contract()
    {
        var vm = CreateVm(new FakeWarehouseApi(), Central());
        Assert.True(vm.ShowPaymentStatusFilter);
        Assert.False(vm.ShowPaymentCombo);     // no payment-method filter on the warehouse list
        Assert.True(vm.ShowDatePresets);
        Assert.Contains(vm.PaymentStatusOptions, o => o.Value == "pending");
    }

    [Fact]
    public void Receive_payment_needs_update_permission()
    {
        Assert.False(CreateVm(new FakeWarehouseApi(), Central(readOnly: true)).CanReceivePayment);
        Assert.True(CreateVm(new FakeWarehouseApi(), Central(readOnly: false)).CanReceivePayment);
    }

    [Fact]
    public void Settlement_is_company_accounts_only()
    {
        var vm = CreateVm(new FakeWarehouseApi(), Central(readOnly: false));
        var settlement = vm.CreateSettlement(new SaleDetail { Id = "b1", BillNo = "1" });
        Assert.True(settlement.PrintEnabled);
        Assert.Equal("b1", settlement.SaleId);
    }

    // ── Menu / navigation permission ────────────────────────────────────

    private static PermissionService For(UserInfo user) => new(new StubAuth(user));

    [Fact]
    public void Central_read_only_user_sees_the_warehouse_sale_list()
    {
        var p = For(Central(readOnly: true));
        Assert.True(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
        Assert.False(p.CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Create));   // billing screen stays hidden
    }

    [Fact]
    public void Store_user_never_sees_the_warehouse_sale_list_even_with_the_module_granted()
    {
        var user = Central();
        user.StoreId = "store-1";
        Assert.False(For(user).CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
    }

    [Fact]
    public void Super_admin_bypasses_and_the_nav_key_is_the_report_key()
    {
        Assert.True(For(new UserInfo { Role = "super_admin" }).CanUseWarehouseModule(AppModules.WarehouseSales, PermissionAction.Read));
        Assert.Equal("WarehouseSaleReport", SaleBillingModes.WarehouseReportNavKey);
    }
}
