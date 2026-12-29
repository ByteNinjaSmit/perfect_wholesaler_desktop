using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class CreditStatementFilterAndStatsTests
{
    [Theory]
    // chip, status, age, minimum amount, idle days
    [InlineData("All open", "open", "all", null, null)]
    [InlineData("Overdue 30+ days", "open", "over30", null, null)]
    [InlineData("Overdue 90+ days", "open", "over90", null, null)]
    [InlineData("10,000 and above", "open", "all", 10000, null)]
    [InlineData("No payment in 30 days", "open", "all", null, 30)]
    [InlineData("Settled", "settled", "all", null, null)]
    public async Task QuickFilter_SetsTheDetailedFilters_AndTheQuery(string chip, string status, string age, int? min, int? idle)
    {
        var service = new FakeCreditStatement();
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        await vm.SelectQuickFilterCommand.ExecuteAsync(vm.QuickChips[^1]);   // start from "Settled"
        await vm.SelectQuickFilterCommand.ExecuteAsync(vm.QuickChips.Single(c => c.Label == chip));

        var query = service.Queries.Last();
        Assert.Equal((status, age, (decimal?)min, (decimal?)null, idle, 1),
            (query.Status, query.Age, query.MinAmount, query.MaxAmount, query.IdleDays, query.Page));
        Assert.Equal(chip, Assert.Single(vm.QuickChips, c => c.IsActive).Label);
        Assert.Equal(age, vm.SelectedAge.Value);
        Assert.Equal(min?.ToString() ?? string.Empty, vm.MinAmountText);
        Assert.Equal(idle?.ToString() ?? string.Empty, vm.IdleDaysText);
    }

    [Fact]
    public async Task DetailedFilters_AreCounted_SentAndClearedTogether()
    {
        var service = new FakeCreditStatement();
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        Assert.Equal("More filters", vm.MoreFiltersText);

        await vm.SelectDirectionCommand.ExecuteAsync(vm.DirectionChips[2]);
        vm.SelectedAge = vm.AgeOptions.Single(o => o.Value == "d60");
        vm.MinAmountText = "1,500";
        vm.MaxAmountText = "9000.50";
        vm.SelectedSort = vm.SortOptions[1];
        vm.SearchText = "ram";
        await vm.ApplyFiltersAsync();

        var query = service.Queries.Last();
        Assert.Equal(("payable", "d60", 1500m, 9000.50m, "oldest"),
            (query.Direction, query.Age, query.MinAmount!.Value, query.MaxAmount!.Value, query.Sort));
        Assert.Equal("More filters (3)", vm.MoreFiltersText);
        Assert.DoesNotContain(vm.QuickChips, c => c.IsActive);
        Assert.Equal("No accounts match these filters", vm.ListState.EmptyText);
        Assert.Contains(("Minimum amount", "1,500"), vm.ExportFilterSummary());
        Assert.Contains(("Age", "31 - 60 days"), vm.ExportFilterSummary());

        await vm.ClearFiltersAsync();
        query = service.Queries.Last();
        Assert.Equal(("all", "open", "all", "outstanding"), (query.Direction, query.Status, query.Age, query.Sort));
        Assert.Null(query.MinAmount);
        Assert.Null(query.MaxAmount);
        Assert.Null(query.IdleDays);
        Assert.True(string.IsNullOrEmpty(query.Search));
        Assert.Equal("More filters", vm.MoreFiltersText);
        Assert.Equal("All open", Assert.Single(vm.QuickChips, c => c.IsActive).Label);
        Assert.Equal("Nothing outstanding here", vm.ListState.EmptyText);
    }

    [Theory]
    [InlineData("abc", "", "", "Enter the amounts as numbers, for example 5000.")]
    [InlineData("500", "100", "", "The minimum amount cannot be more than the maximum.")]
    [InlineData("", "", "400", "Enter the number of days from 1 to 365.")]
    public async Task WrongAmountsOrDays_AreExplained_NotSent(string min, string max, string idle, string message)
    {
        var service = new FakeCreditStatement();
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        vm.MinAmountText = min;
        vm.MaxAmountText = max;
        vm.IdleDaysText = idle;
        var sent = service.Queries.Count;

        await vm.ApplyFiltersAsync();

        Assert.Equal(sent, service.Queries.Count);
        Assert.Equal(message, vm.ListState.ErrorMessage);
    }

    [Fact]
    public async Task Filters_SurviveATabSwitch_AndAReload()
    {
        var service = new FakeCreditStatement { OnGet = _ => Task.FromResult(CreditData.Result(CreditData.Row("customer"))) };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        await vm.SelectQuickFilterCommand.ExecuteAsync(vm.QuickChips.Single(c => c.Label == "Overdue 30+ days"));
        vm.MinAmountText = "200";
        var history = vm.Tabs.Single(t => t.Kind == "history");
        await vm.SelectTabCommand.ExecuteAsync(history);
        vm.SelectedMethod = vm.MethodOptions.Single(o => o.Value == "upi");
        vm.SelectedFlow = vm.FlowOptions[1];
        await vm.SelectDateRangeCommand.ExecuteAsync(vm.DateChips.Single(c => c.Label == "This year"));
        Assert.Equal("More filters (2)", vm.MoreFiltersText);

        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs.Single(t => t.Kind == "customer"));
        await vm.RefreshAsync();   // the same reload a settlement triggers
        var query = service.Queries.Last();
        Assert.Equal(("over30", 200m, "customer"), (query.Age, query.MinAmount!.Value, query.Kind));
        Assert.Equal("More filters (2)", vm.MoreFiltersText);

        await vm.SelectTabCommand.ExecuteAsync(history);
        var moved = service.HistoryQueries.Last();
        var today = POS.Client.Helpers.IstDateTime.Today;
        Assert.Equal(("upi", "in", POS.Client.Helpers.OpeningStockRules.FinancialYearStart(today)),
            (moved.Method, moved.Flow, moved.DateFrom));
    }

    [Theory]
    [InlineData(CreditDateChoice.Today, "2026-12-29", "2026-12-29")]
    [InlineData(CreditDateChoice.Yesterday, "2026-12-28", "2026-12-28")]
    [InlineData(CreditDateChoice.ThisWeek, "2026-12-28", "2026-12-29")]
    [InlineData(CreditDateChoice.ThisMonth, "2026-12-01", "2026-12-29")]
    [InlineData(CreditDateChoice.LastMonth, "2026-11-01", "2026-11-30")]
    [InlineData(CreditDateChoice.ThisYear, "2026-04-01", "2026-12-29")]
    public void HistoryDateChips(CreditDateChoice choice, string from, string to)
    {
        var range = CreditStatementViewModel.RangeOf(choice, new DateTime(2026, 12, 29));   // a Tuesday
        Assert.Equal((from, to), (range.FromParam, range.ToParam));
    }

    [Fact]
    public async Task Stats_LoadOnlyWhenOpened_FollowTheScope_AndOpenATopAccount()
    {
        var top = new CreditTopAccount { Key = "b", Kind = "customer", Name = "Shree Ganesh", Outstanding = 500m };
        var service = new FakeCreditStatement
        {
            OnGet = _ => Task.FromResult(CreditData.Result(CreditData.Row("customer", key: "a"), CreditData.Row("customer", key: "b"))),
            OnStats = _ => Task.FromResult(new CreditStats
            {
                Net = -20m,
                ByKind = new() { new CreditKindTotal { Kind = "customer", Receivable = 500m, Payable = 100m, Accounts = 2 } },
                Monthly = new() { new CreditMonthFlow { Month = "2026-11", MoneyIn = 50m }, new CreditMonthFlow { Month = "2026-12", MoneyOut = 200m } },
                TopReceivable = new() { top },
            }),
        };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        await vm.SelectQuickFilterCommand.ExecuteAsync(vm.QuickChips[1]);
        Assert.Empty(service.StatsQueries);

        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs[1]);

        Assert.True(vm.IsStatsTab);
        Assert.False(vm.ShowSearch);
        Assert.False(vm.CanExport);
        Assert.Equal(new CreditStatsQuery("company", null), Assert.Single(service.StatsQueries));
        Assert.Equal(("Customer", 1d, 0.2d), (vm.Stats.Sections[0].Label, vm.Stats.Sections[0].ReceivableShare, vm.Stats.Sections[0].PayableShare));
        Assert.Equal(("Nov 2026", 0.25d, 1d), (vm.Stats.Months[0].Label, vm.Stats.Months[0].InShare, vm.Stats.Months[1].OutShare));
        Assert.Equal(20m, vm.Stats.NetAmount);
        Assert.Equal("Customer", top.TypeLabel);

        await vm.OpenAccountCommand.ExecuteAsync(top);

        Assert.Equal("customer", vm.SelectedTab.Kind);
        Assert.Equal("b", vm.SelectedRow!.Key);
        var query = service.Queries.Last();
        Assert.Equal(("Shree Ganesh", "all", "customer"), (query.Search, query.Age, query.Kind));
    }

    [Fact]
    public async Task AFailedStatsLoad_ShowsTheMessage()
    {
        var service = new FakeCreditStatement { OnStats = _ => throw new InvalidOperationException("Server is restarting") };
        var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
        await vm.InitAsync();
        await vm.SelectTabCommand.ExecuteAsync(vm.Tabs[1]);

        Assert.Equal("Server is restarting", vm.Stats.ListState.ErrorMessage);
        Assert.False(vm.Stats.HasData);
    }
}
