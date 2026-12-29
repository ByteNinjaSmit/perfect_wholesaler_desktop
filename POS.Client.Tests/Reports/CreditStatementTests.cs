using System.Net;
using System.Reflection;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class CreditStatementRulesTests
{
    [Theory]
    // kind, direction, key, right needed, central only
    [InlineData("customer", "receivable", "s1~m~9", "sales:update", false)]
    [InlineData("customer", "receivable", "warehouse~m~9", "warehouse_sales:update", true)]
    [InlineData("franchise", "receivable", "f", "franchise_sales:update", true)]
    [InlineData("supplier", "payable", "p", "parties:update", true)]
    [InlineData("staff", "payable", "st", "staff_salary:update", false)]
    [InlineData("staff", "receivable", "st", "staff_salary:update", false)]
    [InlineData("expense", "payable", "e", "expenses:create", false)]
    [InlineData("expense", "receivable", "e", "expenses:create", false)]
    public void SettleButton_NeedsTheEndpointsPermission(string kind, string direction, string key, string right, bool centralOnly)
    {
        var row = CreditData.Row(kind, direction, key);

        Assert.True(CreditStatementActions.CanSettle(row, new CreditPermissions(rights: new[] { right })));
        Assert.False(CreditStatementActions.CanSettle(row, new CreditPermissions(rights: new[] { "products:update" })));
        Assert.Equal(!centralOnly, CreditStatementActions.CanSettle(row, new CreditPermissions(central: false, rights: new[] { right })));
    }

    [Theory]
    [InlineData("customer", "payable")]   // store credit, used on the next bill
    [InlineData("franchise", "payable")]  // a store's dues to head office
    [InlineData("supplier", "receivable")]
    public void DirectionsWithoutAFlow_HaveNoSettleButton(string kind, string direction) =>
        Assert.False(CreditStatementActions.CanSettle(CreditData.Row(kind, direction), new CreditPermissions(superAdmin: true)));

    [Fact]
    public void ServerFlagsAndZeroBalance_HideTheSettleButton()
    {
        var admin = new CreditPermissions(superAdmin: true);
        var row = CreditData.Row("customer", key: "c~m~9");
        Assert.True(CreditStatementActions.CanSettle(row, admin));

        row.ViewOnly = true;
        Assert.False(CreditStatementActions.CanSettle(row, admin));
        row.ViewOnly = false;
        row.CanSettle = false;
        Assert.False(CreditStatementActions.CanSettle(row, admin));
        row.CanSettle = true;
        row.Outstanding = 0m;
        Assert.False(CreditStatementActions.CanSettle(row, admin));
    }

    [Theory]
    [InlineData("customer", "receivable", "Receive")]
    [InlineData("franchise", "receivable", "Receive")]
    [InlineData("supplier", "payable", "Pay")]
    [InlineData("staff", "payable", "Pay")]
    [InlineData("staff", "receivable", "Receive")]
    [InlineData("expense", "payable", "Pay")]
    [InlineData("expense", "receivable", "Refund")]
    public void SettleButtonText(string kind, string direction, string expected) =>
        Assert.Equal(expected, CreditStatementActions.SettleLabel(CreditData.Row(kind, direction)));

    [Fact]
    public void StatementButton_PerKind()
    {
        var admin = new CreditPermissions(superAdmin: true);
        foreach (var kind in new[] { "customer", "franchise", "supplier", "expense" })
            Assert.True(CreditStatementActions.CanViewStatement(CreditData.Row(kind), admin), kind);
        Assert.False(CreditStatementActions.CanViewStatement(CreditData.Row("staff"), admin));

        var walkIn = CreditData.Row("customer");
        walkIn.PartyId = null;
        Assert.False(CreditStatementActions.CanViewStatement(walkIn, admin));

        var noParties = new CreditPermissions(rights: new[] { "sales", "purchases" });
        Assert.False(CreditStatementActions.CanViewStatement(CreditData.Row("customer"), noParties));
        Assert.False(CreditStatementActions.CanViewStatement(CreditData.Row("supplier"), noParties));
    }

    [Theory]
    [InlineData("sales", false, true)]
    [InlineData("franchise_sales", false, true)]
    [InlineData("staff_salary", false, true)]
    [InlineData("expenses", false, true)]
    [InlineData("purchases", true, true)]
    [InlineData("purchases", false, false)]        // suppliers are head office only
    [InlineData("warehouse_sales", false, false)]
    [InlineData("inventory", true, false)]
    public void Screen_OpensWhenAnySectionIsReadable(string module, bool central, bool expected) =>
        Assert.Equal(expected, CreditStatementActions.CanOpen(new CreditPermissions(central, rights: new[] { module })));
}

public class CreditStatementViewModelTests
{
    [Fact]
    public async Task Tabs_FollowTheServersKinds_AndShowAmounts()
    {
        var service = new FakeCreditStatement
        {
            OnGet = _ =>
            {
                var result = CreditData.Result(CreditData.Row("customer"));
                result.Kinds = new() { "customer", "franchise" };
                return Task.FromResult(result);
            },
        };
        var vm = CreditData.ViewModel(service, new CreditPermissions(central: false), new UserInfo { StoreId = "s1", StoreName = "Sinnar" });
        await vm.InitAsync();

        var visible = vm.Tabs.Where(t => t.IsVisible).Select(t => t.Label).ToList();
        Assert.Equal(new[] { "All", "Stats", "Customers", "Head Office", "History" }, visible);
        var all = vm.Tabs[0];
        Assert.Equal((300m, 50m), (all.Receivable, all.Payable));
        Assert.Equal(300m, vm.Tabs.Single(t => t.Kind == "customer").Receivable);
        Assert.False(vm.ShowStoreColumnForRows);
        Assert.Equal("s1", service.Queries.Single().StoreId);
    }

    [Fact]
    public async Task ATabTheServerNoLongerAllows_FallsBackToAll()
    {
        var service = new FakeCreditStatement { OnGet = _ => Task.FromResult(CreditData.Result()) };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        service.OnGet = q => Task.FromResult(new CreditStatementResult { Kinds = new() { "customer" } });

        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs.Single(t => t.Kind == "supplier"));

        Assert.Equal("all", vm.SelectedTab.Kind);
        Assert.True(vm.SelectedTab.IsActive);
        Assert.Equal("all", service.Queries.Last().Kind);
        Assert.False(vm.ListState.IsLoading);
    }

    [Fact]
    public async Task ASuperAdminSeesFranchiseAndTheStoreColumn()
    {
        var vm = CreditData.ViewModel(new FakeCreditStatement(), new CreditPermissions(superAdmin: true));
        await vm.InitAsync();

        Assert.Equal("Franchise", vm.Tabs.Single(t => t.Kind == "franchise").Label);
        Assert.True(vm.ShowStoreColumnForRows);
    }

    [Fact]
    public async Task SelectedRowAndTab_SurviveARefresh()
    {
        var service = new FakeCreditStatement
        {
            OnGet = _ => Task.FromResult(CreditData.Result(
                CreditData.Row("customer", key: "a"), CreditData.Row("customer", key: "b"))),
        };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs.Single(t => t.Kind == "customer"));
        vm.SelectedRow = vm.Rows[1];

        await vm.RefreshAsync();

        Assert.Equal("b", vm.SelectedRow!.Key);
        Assert.Same(vm.Rows[1], vm.SelectedRow);
        Assert.Equal("customer", vm.SelectedTab.Kind);
        Assert.Equal("customer", service.Queries.Last().Kind);
        Assert.Same(vm.SelectedRow, vm.Detail.Account);
    }

    [Fact]
    public async Task ASlowOlderReply_IsIgnored()
    {
        var first = new TaskCompletionSource<CreditStatementResult>();
        var service = new FakeCreditStatement { OnGet = _ => first.Task };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        var loading = vm.InitAsync();

        service.OnGet = _ => Task.FromResult(CreditData.Result(CreditData.Row("customer", key: "new")));
        await vm.RefreshAsync();
        first.SetResult(CreditData.Result(CreditData.Row("customer", key: "old")));
        await loading;

        Assert.Equal("new", Assert.Single(vm.Rows).Key);
        Assert.False(vm.ListState.IsLoading);
    }

    [Fact]
    public async Task AFailedLoad_ShowsTheServersMessage_AndRetryRecovers()
    {
        var service = new FakeCreditStatement
        {
            OnGet = _ => throw new ApiException("No permission for any section", HttpStatusCode.Forbidden, null, null),
        };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();

        Assert.True(vm.ListState.HasError);
        Assert.Equal("No permission for any section", vm.ListState.ErrorMessage);
        Assert.False(vm.ListState.IsEmpty);

        service.OnGet = _ => Task.FromResult(CreditData.Result(CreditData.Row("customer")));
        vm.ListState.RetryCommand.Execute(null);
        Assert.False(vm.ListState.HasError);
        Assert.Single(vm.Rows);
    }

    [Fact]
    public async Task History_DefaultsToThisMonth_FiltersByFlowAndAccount()
    {
        var service = new FakeCreditStatement
        {
            OnHistory = _ => Task.FromResult(new CreditHistoryResult
            {
                Rows = new() { new CreditHistoryRow { Kind = "customer", Amount = 70m } },
                Summary = new CreditHistorySummary { ByAccount = new() { new CreditAccountFlow { AccountId = "a1", AccountName = "Cash" } } },
            }),
        };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        Assert.False(vm.ShowDateRange);

        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs.Last());
        Assert.True(vm.ShowDateRange);
        var today = POS.Client.Helpers.IstDateTime.Today;
        var query = service.HistoryQueries.Last();
        Assert.Equal((new DateTime(today.Year, today.Month, 1), today), (query.DateFrom, query.DateTo));
        Assert.Equal("This month", Assert.Single(vm.DateChips, c => c.IsActive).Label);

        vm.SelectedFlow = vm.FlowOptions[1];
        await vm.ToggleAccountCommand.ExecuteAsync(vm.AccountChips.Single());
        Assert.Equal(("in", "a1"), (service.HistoryQueries.Last().Flow, service.HistoryQueries.Last().AccountId));
        Assert.True(vm.AccountChips.Single().IsActive);
        Assert.Equal("Cash", vm.SelectedAccount!.Label);
        await vm.ToggleAccountCommand.ExecuteAsync(vm.AccountChips.Single());
        Assert.Null(service.HistoryQueries.Last().AccountId);
        Assert.Equal("Customer", vm.HistoryRows.Single().TypeLabel);
    }

    [Fact]
    public async Task Export_OfACombinedList_NeedsEveryShownSection()
    {
        var service = new FakeCreditStatement { OnGet = _ => Task.FromResult(CreditData.Result()) };
        var vm = CreditData.ViewModel(service, new CreditPermissions(rights: new[] { "sales", "sales:export", "expenses" }));
        await vm.InitAsync();

        Assert.False(vm.CanExport);   // All includes expenses, which may not be exported
        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs.Single(t => t.Kind == "customer"));
        Assert.True(vm.CanExport);
    }

    [Fact]
    public async Task CustomerReceive_UsesTheFreshOutstanding_AndTheStoresAccounts()
    {
        var service = new FakeCreditStatement
        {
            OnAccount = _ => Task.FromResult(new CreditAccountDetail
            {
                Account = new CreditStatementRow { Outstanding = 80m, Settled = 20m },
            }),
        };
        var row = CreditData.Row("customer", key: "s1~m~9800000000");
        row.StoreId = "s1";

        var request = await CreditData.Actions(service, new CreditPermissions(superAdmin: true)).BuildSettleAsync(row, "company", null);

        var settlement = Assert.IsType<SettlementWindowRequest>(request).Settlement;
        Assert.Equal((80m, 20m, 100m), (settlement.AmountDue, settlement.PaidAmount, settlement.BillTotal));
        Assert.Equal("customer", service.AccountQueries.Single().Kind);
    }

    [Fact]
    public async Task BranchReceive_UsesTheOldestFinancialYearThatStillHasAnUnpaidBill()
    {
        var years = new[]
        {
            new FinancialYear { Id = "fy25", Name = "2025-26", StartDate = new DateTime(2025, 4, 1) },
            new FinancialYear { Id = "fy26", Name = "2026-27", StartDate = new DateTime(2026, 4, 1), IsCurrent = true },
        };
        var yearService = CreditStub.Of<IFinancialYearService>((_, _) => Task.FromResult(years.ToList()));
        var due = "7";
        var franchise = CreditStub.Of<IFranchiseSalesService>((_, _) => Task.FromResult(new FranchiseBranchAccountDetail
        {
            OutstandingBills = new() { new FranchiseOutstandingBill { Id = due, Due = 10m } },
        }));
        var actions = CreditData.Actions(new FakeCreditStatement(), new CreditPermissions(superAdmin: true), franchise, yearService);
        var row = CreditData.Row("franchise");

        var request = Assert.IsType<BranchReceiveRequest>(await actions.BuildSettleAsync(row, null, null));
        Assert.Equal("fy25", YearOf(request.ViewModel));

        due = CreditStatementConstants.OldBalanceBillId;   // only the old balance left in the earlier year
        request = Assert.IsType<BranchReceiveRequest>(await actions.BuildSettleAsync(row, null, null));
        Assert.Equal("fy26", YearOf(request.ViewModel));
    }

    private static object? YearOf(BranchReceiveViewModel vm) =>
        typeof(BranchReceiveViewModel).GetField("_financialYearId", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(vm);
}
