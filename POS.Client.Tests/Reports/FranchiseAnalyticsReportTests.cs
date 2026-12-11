using System.Net.Http;
using System.Text.Json;
using POS.Client.Helpers;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

internal sealed class FakeFranchiseAnalyticsService : IReportAnalyticsService
{
    public List<FranchiseReportRow> Rows { get; set; } = new();
    public Exception? Failure { get; set; }
    public List<ReportQuery> Queries { get; } = new();

    public Task<List<FranchiseReportRow>> GetFranchiseAsync(ReportQuery query)
    {
        Queries.Add(query);
        return Failure != null ? Task.FromException<List<FranchiseReportRow>>(Failure) : Task.FromResult(Rows);
    }

    public Task<List<ProductSalesRow>> GetProductSalesAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<List<ProductPurchaseRow>> GetProductPurchaseAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<List<TransferReportRow>> GetTransfersAsync(ReportQuery query) => throw new NotSupportedException();
}

/// <summary>Branch Accounts + per-branch payments of Franchise Sale List (the screen the report must agree with).</summary>
internal sealed class FakeBranchAccountsService : IFranchiseSalesService
{
    public FranchiseAccountsReport Accounts { get; set; } = new();
    public FranchiseBranchAccountDetail Detail { get; set; } = new();
    public List<string> DetailCalls { get; } = new();

    public Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query) => Task.FromResult(Accounts);
    public Task<FranchiseBranchAccountDetail> GetBranchAccountAsync(string storeId, string? financialYearId)
    {
        DetailCalls.Add(storeId);
        return Task.FromResult(Detail);
    }

    public Task<FranchiseBranchStatement> GetBranchStatementAsync(string storeId, DateTime? from, DateTime? to, string? financialYearId) => throw new NotSupportedException();
    public Task<FranchiseLedger> GetLedgerAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<byte[]> DownloadLedgerPdfAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<PartyStatementWhatsAppResult> SendLedgerWhatsAppAsync(string storeId, DateTime from, DateTime to) => throw new NotSupportedException();
    public Task<FranchiseOpeningBalance> GetOpeningBalanceAsync(string storeId) => throw new NotSupportedException();
    public Task SaveOpeningBalanceAsync(string storeId, FranchiseOpeningBalance balance) => throw new NotSupportedException();
    public Task<Warehouse?> GetWarehouseAsync() => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request) => throw new NotSupportedException();
    public Task<SaleDetail?> GetDetailAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request) => throw new NotSupportedException();
    public Task<string> GetNextBillNoAsync() => throw new NotSupportedException();
    public Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => throw new NotSupportedException();
    public Task<ApiResponse<FranchiseSaleCreateResult>> SettleBranchAsync(string storeId, SettleSaleRequest request, string? financialYearId) => throw new NotSupportedException();
}

public class FranchiseAnalyticsReportTests
{
    // Same payload shape the server builds for BOTH /franchise-sales/accounts and /reports/franchise.
    private const string RowsJson = """
    [
      { "storeId": "s1", "name": "Alpha", "sales": 900, "purchase": 1770, "purchaseTaxable": 1500, "received": 500, "outstanding": 1270,
        "bills": 2, "lastBillDate": "2026-07-01T04:30:00.000Z", "lastPaymentDate": "2026-06-01T04:30:00.000Z",
        "byAccount": [ { "accountId": "a1", "accountName": "Cash in Hand", "accountType": "cash", "method": "cash", "amount": 500, "payments": 1 } ],
        "profit": 270, "marginPct": 30 },
      { "storeId": "s2", "name": "Beta", "sales": 0, "purchase": 2000, "purchaseTaxable": 1700, "received": 2000, "outstanding": 0,
        "bills": 1, "lastBillDate": "2026-06-05T04:30:00.000Z", "lastPaymentDate": "2026-06-05T04:30:00.000Z",
        "byAccount": [ { "accountId": "a1", "accountName": "Cash in Hand", "accountType": "cash", "method": "cash", "amount": 2000, "payments": 1 } ],
        "profit": 0, "marginPct": 0 }
    ]
    """;

    private const string AccountsJson = """
    { "totals": { "bills": 3, "sales": 3770, "received": 2500, "outstanding": 1270, "cashReceived": 2500, "bankReceived": 0, "upiReceived": 0 },
      "branches": [
        { "storeId": "s1", "storeName": "Alpha", "bills": 2, "sales": 1770, "received": 500, "outstanding": 1270,
          "lastBillDate": "2026-07-01T04:30:00.000Z", "lastPaymentDate": "2026-06-01T04:30:00.000Z",
          "byAccount": [ { "accountId": "a1", "accountName": "Cash in Hand", "accountType": "cash", "method": "cash", "amount": 500, "payments": 1 } ] },
        { "storeId": "s2", "storeName": "Beta", "bills": 1, "sales": 2000, "received": 2000, "outstanding": 0,
          "lastBillDate": "2026-06-05T04:30:00.000Z", "lastPaymentDate": "2026-06-05T04:30:00.000Z",
          "byAccount": [ { "accountId": "a1", "accountName": "Cash in Hand", "accountType": "cash", "method": "cash", "amount": 2000, "payments": 1 } ] }
      ] }
    """;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static (FranchiseAnalyticsReportViewModel Vm, FakeFranchiseAnalyticsService Svc, FakeBranchAccountsService Franchise) Build(bool superAdmin = true)
    {
        var svc = new FakeFranchiseAnalyticsService { Rows = JsonSerializer.Deserialize<List<FranchiseReportRow>>(RowsJson, Web)! };
        var franchise = new FakeBranchAccountsService { Accounts = JsonSerializer.Deserialize<FranchiseAccountsReport>(AccountsJson, Web)! };
        var vm = new FranchiseAnalyticsReportViewModel(svc, franchise, new FakeCashBankService(), new FakeFinancialYears(), new FakeStoreService(),
            new FakeAuth(new UserInfo { Username = "u" }), new FakePermissions(superAdmin), new NoopExporter());
        return (vm, svc, franchise);
    }

    [Fact]
    public async Task Load_fills_rows_and_the_stat_strip()
    {
        var (vm, _, _) = Build();
        await vm.InitAsync();

        Assert.Equal(2, vm.Accounts.Groups.Count);
        var t = vm.Totals;
        Assert.Equal((2, 3), (t.Franchises, t.Bills));
        Assert.Equal(900m, t.RetailSales);
        Assert.Equal(3770m, t.Purchase);
        Assert.Equal(2500m, t.Received);
        Assert.Equal(1270m, t.Outstanding);
        Assert.Equal(270m, t.Profit);
        Assert.Equal(30m, t.MarginPct);
        Assert.Equal(2500m, t.CashReceived);
    }

    [Fact]
    public async Task Report_figures_reconcile_with_Branch_Accounts_of_Franchise_Sale_List()
    {
        var (vm, _, franchise) = Build();
        await vm.InitAsync();

        foreach (var branch in franchise.Accounts.Branches)
        {
            var row = vm.Accounts.Groups.Single(g => g.StoreId == branch.StoreId);
            Assert.Equal(branch.Sales, row.Sales);          // purchase billed by the warehouse
            Assert.Equal(branch.Received, row.Received);
            Assert.Equal(branch.Outstanding, row.Outstanding);
            Assert.Equal(branch.Bills, row.Bills);
            Assert.Equal(branch.LastBillDate, row.LastBillDate);
            Assert.Equal(branch.LastPaymentDate, row.LastPaymentDate);
        }
        Assert.Equal(franchise.Accounts.Totals.Sales, vm.Totals.Purchase);
        Assert.Equal(franchise.Accounts.Totals.Received, vm.Totals.Received);
        Assert.Equal(franchise.Accounts.Totals.Outstanding, vm.Totals.Outstanding);
        Assert.Equal(franchise.Accounts.Totals.Bills, vm.Totals.Bills);
        Assert.Equal(franchise.Accounts.Totals.CashReceived, vm.Totals.CashReceived);
    }

    [Fact]
    public async Task Selecting_a_franchise_loads_its_payments_for_the_bottom_pane()
    {
        var (vm, _, franchise) = Build();
        franchise.Detail = new FranchiseBranchAccountDetail
        {
            Payments = new List<FranchiseBranchPayment> { new() { Amount = 500m } },
        };
        await vm.InitAsync();

        vm.Accounts.Selected = vm.Accounts.Groups[0];
        await vm.Accounts.Payments!.LastLoad;

        Assert.Equal(new[] { "s1" }, franchise.DetailCalls);
        Assert.Single(vm.Accounts.Payments.Rows);
        Assert.True(vm.Accounts.SelectedHasReceipts);
    }

    [Fact]
    public async Task Statement_and_Receive_actions_raise_their_requests_and_Receive_needs_a_balance()
    {
        var (vm, _, _) = Build();
        await vm.InitAsync();
        BranchStatementViewModel? statement = null;
        BranchReceiveViewModel? receive = null;
        vm.BranchStatementRequested += s => statement = s;
        vm.ReceiveBranchRequested += r => receive = r;

        vm.ViewBranchStatementCommand.Execute(vm.Accounts.Groups[0]);
        Assert.NotNull(statement);

        vm.ReceiveBranchCommand.Execute(vm.Accounts.Groups[1]); // Beta owes nothing
        Assert.Null(receive);
        vm.ReceiveBranchCommand.Execute(vm.Accounts.Groups[0]);
        Assert.NotNull(receive);
    }

    [Fact]
    public async Task Receive_is_head_office_only()
    {
        var (vm, _, _) = Build(superAdmin: false);
        await vm.InitAsync();
        BranchReceiveViewModel? receive = null;
        vm.ReceiveBranchRequested += r => receive = r;

        Assert.False(vm.CanReceivePayment);
        vm.ReceiveBranchCommand.Execute(vm.Accounts.Groups[0]);
        Assert.Null(receive);
    }

    [Fact]
    public async Task Print_goes_through_the_preview_with_period_and_filters_in_the_header()
    {
        var (vm, _, _) = Build();
        await vm.InitAsync();
        Assert.Contains(vm.ExportFilterSummary(), f => f.Item1 == "Period");

        var doc = vm.BuildPrintDocument();
        Assert.Equal("Franchise Report", doc.Title);
        Assert.Contains(doc.Filters, f => f.Label == "Period");
        Assert.Contains(doc.Filters, f => f.Label == "Total Franchise Profit");
        Assert.Equal(2, doc.Sheets[0].Rows.Count);
        Assert.Equal("Franchise", doc.Sheets[0].Columns[0].Header);

        PrintJob? job = null;
        vm.PrintPreviewRequested += j => job = j;
        vm.PrintCommand.Execute(null);
        Assert.NotNull(job);
        Assert.Equal("Franchise Report", job!.Title);
    }

    [Fact]
    public async Task A_failed_load_is_reported_and_never_shown_as_an_empty_report()
    {
        var (vm, svc, _) = Build();
        svc.Failure = new HttpRequestException("403 Forbidden");
        await vm.InitAsync();

        Assert.Empty(vm.Accounts.Groups);
        Assert.False(string.IsNullOrWhiteSpace(vm.ErrorMessage));
    }

    [Fact]
    public async Task Payment_status_filter_is_sent_to_the_server()
    {
        var (vm, svc, _) = Build();
        await vm.InitAsync();
        vm.SelectedPaymentStatus = vm.PaymentStatusOptions.First(o => !string.IsNullOrEmpty(o.Value));
        await vm.RefreshAsync();

        Assert.Equal(vm.SelectedPaymentStatus.Value, svc.Queries.Last().PaymentStatus);
    }
}
