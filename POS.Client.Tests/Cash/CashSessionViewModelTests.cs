using System.Net.Http;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using Xunit;
using static POS.Client.Tests.Cash.CashSessionTestData;

namespace POS.Client.Tests.Cash;

public class CashSessionViewModelTests
{
    [Fact]
    public async Task A_server_without_cash_in_has_its_open_rows_filled_from_the_preview()
    {
        var open = Session("open");
        var closed = Session("closed", open: false);
        var service = new FakeCashSessionService
        {
            OnList = () => new List<CashSession> { open, closed },
            OnPreview = _ => Preview(open),
        };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "open" }, service.Previews);
        Assert.Equal(("₹ 1,050", "₹ 180", "₹ 5,870"), (open.CashInDisplay, open.CashOutDisplay, open.ExpectedDisplay));
        Assert.Equal("sessions", vm.SessionNoun);
    }

    [Fact]
    public async Task A_preview_that_fails_shows_not_available_never_zero()
    {
        var open = Session();
        var service = new FakeCashSessionService
        {
            OnList = () => new List<CashSession> { open },
            OnActive = _ => open,
            OnPreview = _ => throw new HttpRequestException("timeout"),
        };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.Equal(SessionMoney.NotAvailable, open.ExpectedDisplay);
        Assert.Equal(SessionMoney.NotAvailable, vm.ActiveFigures.Single(f => f.Label == "Expected now").Value);
        Assert.Equal("₹ 5,000.00", vm.ActiveFigures[0].Value);
        Assert.Contains("timeout", vm.FiguresError);
        Assert.Equal("session", vm.SessionNoun);
    }

    [Fact]
    public async Task A_server_with_cash_in_is_not_asked_for_previews_of_the_rows()
    {
        var open = Session();
        open.CashIn = 10;
        open.CashOut = 0;
        open.ExpectedClosingCash = 5010;
        var unknown = Session("u");
        unknown.ExpectedUnavailable = true;
        var service = new FakeCashSessionService { OnList = () => new List<CashSession> { open, unknown } };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.Empty(service.Previews);
        Assert.Equal((2, "₹ 5,010"), (vm.List.Items.Count, open.ExpectedDisplay));
    }

    [Fact]
    public async Task The_card_shows_the_figures_and_warns_about_a_session_of_an_earlier_day()
    {
        var old = Session(openedAt: DateTime.Now.AddDays(-2));
        var service = new FakeCashSessionService { OnActive = _ => old, OnPreview = _ => Preview(old) };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.True(vm.HasStaleWarning);
        Assert.Equal(new[] { "Opening", "Cash in", "Cash out", "Expected now", "Book balance" },
            vm.ActiveFigures.Select(f => f.Label));
        Assert.False(vm.ShowNoSession);

        var today = Session(openedAt: DateTime.Now);
        service.OnActive = _ => today;
        await vm.RefreshAsync();
        Assert.False(vm.HasStaleWarning);
    }

    [Fact]
    public async Task A_failed_active_check_is_not_shown_as_no_open_session()
    {
        var service = new FakeCashSessionService { OnActive = _ => throw new HttpRequestException("offline") };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.True(vm.HasActiveError);
        Assert.False(vm.ShowNoSession);
    }

    [Fact]
    public async Task Export_leaves_counted_and_difference_blank_for_an_open_session()
    {
        var open = Session("open");
        var closed = Session("closed", open: false);
        closed.Difference = 0;
        var service = new FakeCashSessionService
        {
            OnList = () => new List<CashSession> { open, closed },
            OnPreview = _ => Preview(open),
        };
        var vm = Screen(service);

        var page = await vm.FetchExportPageAsync(1, 100, default);

        object? Cell(string header, int row) => vm.ExportColumns.Single(c => c.Header == header).Value(page.Rows[row]);
        Assert.Equal((5870m, 1050m, 180m), (Cell("Expected", 0), Cell("Cash In", 0), Cell("Cash Out", 0)));
        Assert.Null(Cell("Counted", 0));
        Assert.Null(Cell("Difference", 0));
        Assert.Equal(135430.50m, Cell("Counted", 1));
        Assert.Equal(0m, Cell("Difference", 1));
        Assert.Equal(string.Empty, ExportFormatting.FormatCell(ExportCellKind.Currency, Cell("Counted", 0)));
    }
}
