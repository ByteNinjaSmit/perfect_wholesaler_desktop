using System.Net.Http;
using System.Net;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Services.Export;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Sessions;
using Xunit;
using static POS.Client.Tests.Cash.CashSessionTestData;

namespace POS.Client.Tests.Cash;

public class SessionDetailViewModelTests
{
    private static async Task<SessionDetailViewModel> Loaded(FakeCashSessionService service)
    {
        var vm = Detail(service);
        await vm.LoadAsync();
        return vm;
    }

    private static Task<SessionDetailViewModel> Loaded(bool open = true, int lines = 25, bool warnings = true)
    {
        var service = new FakeCashSessionService();
        service.OnFlow = _ => Flow(Session(open: open), lines, warnings);
        return Loaded(service);
    }

    [Fact]
    public async Task The_table_starts_with_the_opening_cash_and_ends_with_the_expected_cash()
    {
        var vm = await Loaded();

        Assert.Equal(27, vm.Rows.Count);
        Assert.Equal((FlowRowKind.Opening, 100000m), (vm.Rows[0].Kind, vm.Rows[0].Balance));
        Assert.Equal((FlowRowKind.Expected, "Expected now"), (vm.Rows[^1].Kind, vm.Rows[^1].Type));
        Assert.Equal(vm.Rows[^2].Balance, vm.Rows[^1].Balance);
        var running = 100000m;
        foreach (var row in vm.Rows.Skip(1).SkipLast(1))
        {
            running += (row.MoneyIn ?? 0) - (row.MoneyOut ?? 0);
            Assert.Equal(running, row.Balance);
        }
        Assert.Equal("25 entries", vm.FooterText);
    }

    [Fact]
    public async Task Correction_and_replaced_lines_are_marked()
    {
        var vm = await Loaded();

        Assert.Contains("Correction", vm.Rows[4].TypeText);
        Assert.Contains("Changed later", vm.Rows[5].TypeText);
    }

    [Fact]
    public async Task Money_in_money_out_and_search_filter_the_lines_and_keep_the_two_ends()
    {
        var vm = await Loaded();

        vm.ShowOut = true;
        Assert.All(vm.Rows.Skip(1).SkipLast(1), r => Assert.True(r.MoneyOut > 0));
        Assert.StartsWith($"Showing {vm.Rows.Count - 2} of 25 entries", vm.FooterText);

        vm.ShowIn = true;
        Assert.All(vm.Rows.Skip(1).SkipLast(1), r => Assert.True(r.MoneyIn > 0));

        vm.ShowAll = true;
        vm.SearchText = "shivneri";
        Assert.All(vm.Rows.Skip(1).SkipLast(1), r => Assert.Equal("Shivneri Transport Services", r.Party));
        Assert.True(vm.Rows.Count > 2);
        Assert.Equal((FlowRowKind.Opening, FlowRowKind.Expected), (vm.Rows[0].Kind, vm.Rows[^1].Kind));

        vm.SearchText = "1241";
        Assert.Equal("1241", Assert.Single(vm.Rows.Skip(1).SkipLast(1)).RefNo);
    }

    [Fact]
    public async Task A_click_on_a_group_filters_to_it_and_a_second_click_shows_all()
    {
        var vm = await Loaded();
        var salary = vm.Groups.Single(g => g.Label == "Salary");

        vm.SelectGroupCommand.Execute(salary);

        Assert.True(salary.IsSelected);
        Assert.Equal(salary.Caption, $"Salary ({vm.Rows.Count - 2})");
        Assert.All(vm.Rows.Skip(1).SkipLast(1), r => Assert.Equal("Salary", r.Type));

        vm.SelectGroupCommand.Execute(salary);

        Assert.False(salary.IsSelected);
        Assert.Equal(27, vm.Rows.Count);
    }

    [Fact]
    public async Task A_line_of_a_group_that_netted_to_nothing_is_not_counted_in_another()
    {
        var service = new FakeCashSessionService();
        service.OnFlow = _ =>
        {
            var flow = Flow(Session(), 7);
            // A settlement and its cancellation: same ledger source as a sale, but no chip of their own.
            flow.Lines[1].Source = "sale";
            flow.Groups.RemoveAll(g => g.Key == "dues");
            return flow;
        };
        var vm = await Loaded(service);

        vm.SelectGroupCommand.Execute(vm.Groups.Single(g => g.Key == "sale"));

        Assert.Equal("1240", Assert.Single(vm.Rows.Skip(1).SkipLast(1)).RefNo);
    }

    [Fact]
    public async Task Warnings_are_counted_on_the_checks_tab_and_listed_in_the_banner()
    {
        var vm = await Loaded();

        Assert.Equal((2, "Checks (2)", true), (vm.WarningCount, vm.ChecksHeader, vm.HasWarnings));
        // The banner says what is wrong, not the name of the check.
        Assert.Equal(vm.Checks.Where(c => c.IsWarning).Select(c => c.Detail), vm.WarningSummary.Split('\n'));
        Assert.DoesNotContain("All cash is in the tally", vm.WarningSummary);
        Assert.Equal(2, vm.Checks[1].Items.Count);
        Assert.False(vm.Checks[2].IsWarning);

        var clean = await Loaded(warnings: false);
        Assert.Equal((0, "Checks"), (clean.WarningCount, clean.ChecksHeader));
    }

    [Fact]
    public async Task A_closed_session_shows_counted_and_difference()
    {
        var vm = await Loaded(open: false);

        Assert.Equal(new[] { "Opening", "Cash in", "Cash out", "Expected", "Counted", "Difference" },
            vm.Figures.Select(f => f.Label));
        Assert.Equal("Short ₹ 50", vm.Figures[^1].Value);
        Assert.Equal("Expected", vm.Rows[^1].Type);
        Assert.True(vm.HasClosingCount);
    }

    [Fact]
    public async Task A_failed_load_shows_the_error_and_retry_loads_again()
    {
        var service = new FakeCashSessionService { OnFlow = _ => throw new HttpRequestException("No connection") };
        var vm = await Loaded(service);

        Assert.Equal(("No connection", true, false, false), (vm.ErrorMessage, vm.HasError, vm.HasData, vm.CanExport));
        Assert.Empty(vm.Figures);
        Assert.Empty(vm.Rows);

        service.OnFlow = _ => Flow(Session());
        await vm.RetryCommand.ExecuteAsync(null);

        Assert.Equal((false, true), (vm.HasError, vm.HasData));
        Assert.Equal(27, vm.Rows.Count);
    }

    [Fact]
    public async Task A_session_that_is_not_found_is_an_error_not_an_old_server()
    {
        var service = new FakeCashSessionService
        {
            OnFlow = _ => throw new ApiException("Cash session not found", HttpStatusCode.NotFound,
                "CASH_SESSION_NOT_FOUND", null),
        };

        var vm = await Loaded(service);

        Assert.Equal("Cash session not found", vm.ErrorMessage);
    }

    [Fact]
    public async Task An_older_server_still_gives_the_figures_of_an_open_session()
    {
        var session = Session();
        var service = new FakeCashSessionService
        {
            OnGetById = _ => session, OnPreview = _ => Preview(session),
        };

        var vm = await Loaded(service);

        Assert.Equal(new[] { "₹ 5,000.00", "₹ 1,050.00", "₹ 180.00", "₹ 5,870.00", "₹ 5,900.50" },
            vm.Figures.Select(f => f.Value));
        Assert.Equal(SessionDetailViewModel.NeedsServerUpdateMessage, vm.FlowNotice);
        Assert.Equal(SessionDetailViewModel.NeedsServerUpdateMessage, vm.ChecksNotice);
        Assert.False(vm.ShowLines);
        Assert.Contains("Cash in Hand", vm.AccountText);
    }

    [Fact]
    public async Task An_older_server_shows_an_error_when_the_preview_fails_too()
    {
        var service = new FakeCashSessionService { OnGetById = _ => Session() };

        var vm = await Loaded(service);

        Assert.True(vm.HasError);
        Assert.Empty(vm.Figures);
    }

    [Fact]
    public async Task A_session_without_a_linked_account_says_why_there_are_no_lines()
    {
        var service = new FakeCashSessionService
        {
            OnFlow = _ =>
            {
                var flow = Flow(Session(open: false), 0);
                flow.LinesAvailable = false;
                return flow;
            },
        };

        var vm = await Loaded(service);

        Assert.Equal(SessionDetailViewModel.NoLinesMessage, vm.FlowNotice);
        Assert.False(vm.ShowLines);
        Assert.False(vm.CanExport);
    }

    [Fact]
    public async Task Export_holds_the_rows_on_screen()
    {
        var exporter = new NoopExporter();
        var service = new FakeCashSessionService { OnFlow = _ => Flow(Session()) };
        var vm = Detail(service, exporter);
        await vm.LoadAsync();
        vm.ShowOut = true;

        vm.BeginExport();
        var page = await vm.FetchExportPageAsync(1, 100, default);
        await vm.ExportExcelCommand.ExecuteAsync(null);

        Assert.Equal(vm.Rows.Count, page.TotalCount);
        Assert.Equal(new[] { ExportFileType.Excel }, exporter.Calls);
        Assert.Contains(("Show", "Money out"), vm.ExportFilterSummary());
        var moneyOut = vm.ExportColumns.Single(c => c.Header == "Money Out");
        Assert.Equal(vm.Rows.Sum(r => r.MoneyOut ?? 0), page.Rows.Sum(r => (decimal?)moneyOut.Value(r) ?? 0));
    }
}
