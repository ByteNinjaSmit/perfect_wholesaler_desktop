using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staffing;

public class StaffMoneyTests
{
    private readonly FakeMoney _money = new();
    private readonly FakeStaff _staff = new();
    private readonly FakeSettlements _settlements = new();
    private readonly FakeSlips _slips = new();
    private readonly Rights _rights = new();

    private StaffMoneyTabViewModel Tab() => new(_money, _staff, _settlements, new Billing.FakeCashBankService(), _slips,
        _rights, new FakeExporter(), () => Sample.Today);

    private async Task<StaffMoneyTabViewModel> ShownAsync(string search = "", string? storeId = null)
    {
        var vm = Tab();
        await vm.ShowAsync(new StaffHubFilter(storeId, search));
        return vm;
    }

    private static MoneyTile Tile(StaffMoneyTabViewModel vm, string kind) => vm.Tiles.Single(t => t.Kind == kind);

    [Fact]
    public async Task This_month_is_shown_first_with_totals_per_kind()
    {
        _staff.People.Add(new Models.Staff { Id = "s0", Name = "Asha Patil" });

        var vm = await ShownAsync(storeId: "st1");

        var query = _money.Calls.Single().Query;
        Assert.Equal((new DateTime(2026, 12, 1), Sample.Today, "st1", null, null),
            (query.From, query.To, query.StoreId, query.Kind, query.StaffId));
        Assert.Equal(8, vm.List.Items.Count);
        Assert.Equal("₹8,000.00", Tile(vm, "advance_given").AmountLabel); // the opening advance is left out
        Assert.Equal("₹12,50,000.00", Tile(vm, "bonus").AmountLabel);
        Assert.Equal(new[] { "All staff", "Asha Patil" }, vm.Persons.Select(p => p.Name));
    }

    [Fact]
    public async Task A_total_card_filters_and_clears_while_the_cards_keep_every_kind()
    {
        var vm = await ShownAsync();

        vm.ToggleKindCommand.Execute(Tile(vm, "bonus"));
        await vm.Loading;

        Assert.True(Tile(vm, "bonus").IsActive);
        Assert.All(vm.List.Items, r => Assert.Equal("bonus", r.Kind));
        Assert.Equal("₹18,500.00", Tile(vm, "salary_paid").AmountLabel);

        vm.ToggleKindCommand.Execute(Tile(vm, "bonus"));
        await vm.Loading;

        Assert.False(Tile(vm, "bonus").IsActive);
        Assert.Equal(8, vm.List.Items.Count);
    }

    [Fact]
    public async Task A_kind_the_user_may_not_see_has_no_card()
    {
        _money.Hidden.Add("bonus");

        var vm = await ShownAsync();

        Assert.False(Tile(vm, "bonus").IsVisible);
        Assert.True(Tile(vm, "goods").IsVisible);
    }

    [Fact]
    public async Task Last_month_and_a_date_range_that_never_runs_backwards()
    {
        var vm = await ShownAsync();

        vm.LastMonthCommand.Execute(null);
        await vm.Loading;
        var query = _money.Calls[^1].Query;
        Assert.Equal((new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)), (query.From, query.To));

        vm.FromDate = new DateTime(2026, 12, 10);
        Assert.Equal(new DateTime(2026, 12, 10), vm.ToDate);
    }

    [Fact]
    public async Task Search_filters_the_whole_period_by_name_and_recounts()
    {
        _money.All = Enumerable.Range(0, 260)
            .Select(i => Sample.Money(i, "advance_given", 100, "out", name: i % 2 == 0 ? "Asha Patil" : "Chetan More"))
            .ToList();

        var vm = await ShownAsync(search: "chetan");

        Assert.Equal(130, vm.List.Items.Count);
        Assert.All(vm.List.Items, r => Assert.Equal("Chetan More", r.Staff.Name));
        Assert.Equal("₹13,000.00", Tile(vm, "advance_given").AmountLabel);
    }

    [Fact]
    public async Task Paging_asks_the_server_and_a_new_filter_starts_at_page_one()
    {
        _money.All = Enumerable.Range(0, 60).Select(i => Sample.Money(i, "bonus", 10, "out")).ToList();
        var vm = await ShownAsync();

        await vm.List.NextPageCommand.ExecuteAsync(null);
        Assert.Equal(2, _money.Calls[^1].Page);

        vm.ToDate = Sample.Today.AddDays(-1);
        await vm.Loading;
        Assert.Equal(1, _money.Calls[^1].Page);
    }

    [Fact]
    public async Task A_stale_reply_does_not_replace_the_newer_one()
    {
        var slow = new TaskCompletionSource<StaffMoneyPage>();
        _money.On = (query, page, limit) => query.StoreId == "slow" ? slow.Task : Task.FromResult(_money.Page(query, page, limit));
        var vm = Tab();

        var first = vm.ShowAsync(new StaffHubFilter("slow", ""));
        await vm.ShowAsync(new StaffHubFilter("fast", ""));
        slow.SetResult(new StaffMoneyPage { Totals = new StaffMoneyTotals { Bonus = 1 } });
        await first;

        Assert.Equal(8, vm.List.Items.Count);
        Assert.Equal("₹12,50,000.00", Tile(vm, "bonus").AmountLabel);
    }

    [Fact]
    public async Task Row_buttons_follow_the_row_and_the_rights()
    {
        var vm = await ShownAsync();
        var rows = vm.List.Items;

        Assert.Equal(new[] { "m1", "m6" }, rows.Where(r => r.ShowReceiveBack).Select(r => r.Id));
        Assert.Equal(new[] { "m0" }, rows.Where(r => r.ShowSlip).Select(r => r.Id));

        _rights.Deny(AppModules.StaffSalary, PermissionAction.Update, PermissionAction.Read);
        await vm.RefreshAsync();

        Assert.DoesNotContain(vm.List.Items, r => r.ShowReceiveBack || r.ShowSlip);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Receive_Back_opens_the_window_for_that_person_and_refreshes_after_saving(bool saved)
    {
        _settlements.Balances.Add(new StaffBalance { StaffId = "s1", Name = Sample.Names[1], Credit = 3500 });
        var vm = await ShownAsync();
        StaffBalance? opened = null;
        var changed = 0;
        vm.ShowReceiveBack = balance => { opened = balance; return saved; };
        vm.Changed += () => changed++;
        var loads = _money.Calls.Count;

        await vm.ReceiveBackCommand.ExecuteAsync(vm.List.Items.Single(r => r.Id == "m1"));

        Assert.Equal("s1", opened!.StaffId);
        Assert.Equal(saved ? 1 : 0, changed);
        Assert.Equal(saved, _money.Calls.Count > loads);
    }

    [Fact]
    public async Task Slip_opens_the_salary_it_came_from()
    {
        var vm = await ShownAsync();

        await vm.SlipCommand.ExecuteAsync(vm.List.Items.Single(r => r.Id == "m0"));

        Assert.Equal("src0", _slips.Opened.Single());
    }

    [Fact]
    public async Task Export_has_every_row_of_the_filter_and_the_totals()
    {
        _money.All = Enumerable.Range(0, 250).Select(i => Sample.Money(i, "bonus", 10, "out")).ToList();
        var vm = await ShownAsync();
        IExportableList list = vm;

        list.BeginExport();
        var rows = new List<object>();
        for (var page = 1; page <= 3; page++) rows.AddRange((await list.FetchExportPageAsync(page, 100, default)).Rows);

        Assert.Equal(250, rows.Count);
        Assert.Equal("₹2,500.00", list.ExportSections().Single().Items.Single(r => r.Label == "Bonus").Value);
        Assert.True(list.CanExport);

        _rights.Deny(AppModules.StaffSalary).Deny(AppModules.CashAdvances).Deny(AppModules.StaffIncentive);
        Assert.False(list.CanExport);
    }

    // ── One person ──────────────────────────────────────────────────
    private StaffPersonMoneyViewModel Person() => new(_money, _slips, _rights, () => Sample.Today);

    [Fact]
    public async Task A_persons_history_is_read_whole_and_paged_with_show_more()
    {
        _money.All = Enumerable.Range(0, 30).Select(i => Sample.Money(0, "bonus", i + 1, "out")).ToList();
        var vm = Person();

        await vm.ShowAsync("s0");

        var query = _money.Calls.Single().Query;
        Assert.Equal((new DateTime(2020, 1, 1), Sample.Today, "s0"), (query.From, query.To, query.StaffId));
        Assert.Equal(20, vm.Rows.Count);
        Assert.True(vm.HasMore);

        await vm.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(30, vm.Rows.Count);
        Assert.False(vm.HasMore);
    }

    [Fact]
    public async Task A_person_without_money_history_and_a_failed_load()
    {
        _money.All = new();
        var vm = Person();
        await vm.ShowAsync("s0");
        Assert.Equal("No money history yet.", vm.EmptyText);

        _money.On = (_, _, _) => Task.FromException<StaffMoneyPage>(new InvalidOperationException("No connection"));
        await vm.RetryCommand.ExecuteAsync(null);
        Assert.Equal("Could not load the money history: No connection", vm.ErrorMessage);
        Assert.True(vm.CanRetry);
    }

    [Fact]
    public async Task Without_any_money_right_nothing_is_asked_for()
    {
        _rights.Deny(AppModules.StaffSalary).Deny(AppModules.CashAdvances).Deny(AppModules.StaffIncentive);
        var vm = Person();

        await vm.ShowAsync("s0");

        Assert.False(vm.CanRead);
        Assert.Empty(_money.Calls);
    }

    [Fact]
    public async Task Another_persons_late_reply_is_dropped()
    {
        var slow = new TaskCompletionSource<StaffMoneyPage>();
        _money.On = (query, page, limit) => query.StaffId == "s0" ? slow.Task : Task.FromResult(_money.Page(query, page, limit));
        var vm = Person();

        var first = vm.ShowAsync("s0");
        await vm.ShowAsync("s1");
        slow.SetResult(new StaffMoneyPage { Rows = { Sample.Money(5, "goods", 1, "none") } });
        await first;

        Assert.All(vm.Rows, r => Assert.Equal("s1", r.Staff.Id));
    }

    // ── Calendar ────────────────────────────────────────────────────
    private static Models.Staff Asha(string status = "active") => new()
    {
        Id = "s0", Name = "Asha Patil", Status = status, JoiningDate = "2026-10-05",
        ExitDate = status == "active" ? null : "2026-11-20",
    };

    private StaffMonthCalendarViewModel Calendar(Func<bool>? answer = null)
    {
        _staff.OnAttendance = (_, start, _) => Task.FromResult(new List<StaffAttendance>
        {
            new() { Date = start![..8] + "01", Status = "present" },
            new() { Date = start[..8] + "02", Status = "absent" },
        });
        return new StaffMonthCalendarViewModel(_staff, _rights, () => Sample.Today) { Confirm = (_, _) => answer?.Invoke() ?? true };
    }

    [Fact]
    public async Task The_month_is_laid_out_from_Monday_with_totals()
    {
        var vm = Calendar();

        await vm.ShowAsync(Asha());

        Assert.Equal("December 2026", vm.MonthTitle);
        Assert.Equal(1 + 31, vm.Slots.Count); // 1 Dec 2026 is a Tuesday
        Assert.False(vm.Slots[0].HasDay);
        Assert.Equal(("1", "P"), (vm.Slots[1].Number, vm.Slots[1].Code));
        Assert.Equal("A", vm.Slots[2].Code);
        Assert.Equal((1, 1, 12), (vm.PresentCount, vm.AbsentCount, vm.NotMarkedCount));
        Assert.False(vm.NextMonthCommand.CanExecute(null));
    }

    [Fact]
    public async Task Months_go_back_to_the_joining_month()
    {
        var vm = Calendar();
        await vm.ShowAsync(Asha());

        await vm.PrevMonthCommand.ExecuteAsync(null);
        await vm.PrevMonthCommand.ExecuteAsync(null);

        Assert.Equal("October 2026", vm.MonthTitle);
        Assert.False(vm.PrevMonthCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Correcting_a_past_day_asks_first(bool answer, int saved)
    {
        var vm = Calendar(() => answer);
        var changed = 0;
        vm.Changed += () => changed++;
        await vm.ShowAsync(Asha());

        await vm.CorrectDayCommand.ExecuteAsync(vm.Slots[1]);

        Assert.Equal(saved, _staff.Marks.Count);
        Assert.Equal(saved, changed);
        if (saved > 0) Assert.Equal(("s0", "absent", "2026-12-01"), (_staff.Marks[0].StaffId, _staff.Marks[0].Status, _staff.Marks[0].Date));
    }

    [Fact]
    public async Task Someone_who_left_opens_on_the_last_month_and_cannot_be_changed()
    {
        var vm = Calendar();

        await vm.ShowAsync(Asha("inactive"));

        Assert.Equal("November 2026", vm.MonthTitle);
        Assert.DoesNotContain(vm.Slots, s => s.CanCorrect);
    }

    [Fact]
    public async Task Without_create_right_the_calendar_is_read_only()
    {
        _rights.Deny(AppModules.StaffAttendance, PermissionAction.Create);
        var vm = Calendar();

        await vm.ShowAsync(Asha());
        await vm.CorrectDayCommand.ExecuteAsync(vm.Slots[1]);

        Assert.Empty(_staff.Marks);
        Assert.Equal(string.Empty, vm.Hint);
    }
}
