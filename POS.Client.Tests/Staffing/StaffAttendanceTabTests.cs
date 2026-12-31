using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staffing;

public class StaffAttendanceTabTests
{
    private readonly FakeBoard _board = new();
    private readonly FakeStaff _staff = new();
    private readonly Rights _rights = new();
    private readonly List<(string Message, string Title)> _asked = new();
    private readonly List<string> _warnings = new();
    private bool _answer = true;
    private DateTime _today = Sample.Today;
    private int _changed;

    private const string Module = AppModules.StaffAttendance;

    private async Task<StaffAttendanceTabViewModel> ShownAsync(string? storeId = null, string search = "")
    {
        var vm = new StaffAttendanceTabViewModel(_board, _staff, _rights, new FakeExporter(), () => _today)
        {
            Confirm = (message, title) => { _asked.Add((message, title)); return _answer; },
            Warn = (message, _) => _warnings.Add(message),
        };
        vm.Changed += () => _changed++;
        await vm.ShowAsync(new StaffHubFilter(storeId, search));
        return vm;
    }

    private static StaffAttendanceLine Line(StaffAttendanceTabViewModel vm, string id) => vm.Lines.Single(l => l.StaffId == id);

    // Sample board: 1 checked in, 2 not marked, 3 absent, 4 checked out.

    [Fact]
    public async Task Opens_on_today_with_counts_on_top()
    {
        var vm = await ShownAsync("st1");

        Assert.Equal((Sample.Today, "st1"), _board.DayLoads.Single());
        Assert.Equal(14, vm.Lines.Count);
        Assert.Equal((7, 3, 4, 3), (vm.PresentCount, vm.AbsentCount, vm.NotMarkedCount, vm.CheckedOutCount));
        Assert.StartsWith("Today · ", vm.DayTitle);
        Assert.False(vm.NextDayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Search_hides_people_but_not_the_counts()
    {
        var vm = await ShownAsync(search: "patil");

        Assert.Equal(2, vm.Lines.Count);
        Assert.Equal(7, vm.PresentCount);
    }

    [Fact]
    public async Task Present_is_saved_without_a_question_today_and_updates_the_line_in_place()
    {
        var vm = await ShownAsync();
        var line = Line(vm, "2");

        await vm.MarkPresentCommand.ExecuteAsync(line);

        var request = Assert.Single(_staff.Marks);
        Assert.Equal(("2", "present", null), (request.StaffId, request.Status, request.Date));
        Assert.Empty(_asked);
        Assert.Same(line, Line(vm, "2"));
        Assert.True(line.IsPresent);
        Assert.True(line.ShowCheckOut);
        Assert.Equal((8, 3), (vm.PresentCount, vm.NotMarkedCount));
        Assert.Single(_board.DayLoads);
        Assert.Equal(1, _changed);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Undoing_a_check_in_asks_first(bool answer, int saved)
    {
        _answer = answer;
        var vm = await ShownAsync();

        await vm.MarkAbsentCommand.ExecuteAsync(Line(vm, "1"));

        Assert.Contains("Undo check-in for Asha Patil?", _asked.Single().Message);
        Assert.Equal(saved, _staff.Marks.Count);
    }

    [Fact]
    public async Task Without_update_right_a_check_in_cannot_be_undone()
    {
        _rights.Deny(Module, PermissionAction.Update);
        var vm = await ShownAsync();

        await vm.MarkAbsentCommand.ExecuteAsync(Line(vm, "1"));

        Assert.False(Line(vm, "1").CanChooseAbsent);
        Assert.True(Line(vm, "2").CanChooseAbsent);
        Assert.False(Line(vm, "1").ShowCheckOut);
        Assert.False(vm.ShowMarkAll);
        Assert.False(vm.ShowCheckOutAll);
        Assert.True(vm.ShowMarkRest);
        Assert.Empty(_staff.Marks);
    }

    [Fact]
    public async Task Without_create_right_nothing_can_be_marked()
    {
        _rights.Deny(Module, PermissionAction.Create);
        var vm = await ShownAsync();

        await vm.MarkPresentCommand.ExecuteAsync(Line(vm, "2"));
        await vm.MarkRestPresentCommand.ExecuteAsync(null);
        await vm.MarkAllPresentCommand.ExecuteAsync(null);

        Assert.False(Line(vm, "2").ShowSwitch);
        Assert.False(vm.ShowMarkRest);
        Assert.Empty(_staff.Marks);
        Assert.Empty(_board.Bulks);
    }

    [Fact]
    public async Task A_past_day_is_loaded_by_the_day_endpoint_and_every_change_asks()
    {
        var vm = await ShownAsync();

        vm.PrevDayCommand.Execute(null);
        await vm.Loading;
        await vm.MarkPresentCommand.ExecuteAsync(Line(vm, "2"));

        Assert.Equal(Sample.Today.AddDays(-1), _board.DayLoads[^1].Date);
        Assert.Equal("Correct Attendance", _asked.Single().Title);
        Assert.Equal("Mark 14-Dec as Present for Balasaheb Dnyaneshwar Kulkarni-Deshmukh?", _asked.Single().Message);
        Assert.Equal("2026-12-14", _staff.Marks.Single().Date);
        Assert.False(vm.ShowCheckOutAll);
        Assert.False(Line(vm, "1").ShowCheckOut);
    }

    [Fact]
    public async Task The_date_never_goes_into_the_future()
    {
        var vm = await ShownAsync();

        vm.Date = Sample.Today.AddDays(5);

        Assert.Equal(Sample.Today, vm.Date);
    }

    [Fact]
    public async Task A_refused_mark_shows_the_reason_and_reloads()
    {
        _staff.Refuse = "They have left.";
        var vm = await ShownAsync();

        await vm.MarkPresentCommand.ExecuteAsync(Line(vm, "2"));

        Assert.Equal("They have left.", vm.ErrorMessage);
        Assert.Equal(2, _board.DayLoads.Count);
        Assert.Equal(0, _changed);
    }

    [Fact]
    public async Task Check_out_asks_and_saves()
    {
        var vm = await ShownAsync();

        await vm.CheckOutCommand.ExecuteAsync(Line(vm, "1"));

        Assert.Equal("Check out Asha Patil now?", _asked.Single().Message);
        Assert.Equal("1", _staff.CheckOuts.Single().StaffId);
        Assert.False(Line(vm, "1").ShowCheckOut);
    }

    [Fact]
    public async Task Mark_rest_present_touches_only_the_unmarked_and_does_not_ask_today()
    {
        var vm = await ShownAsync("st1");

        await vm.MarkRestPresentCommand.ExecuteAsync(null);

        var request = Assert.Single(_board.Bulks);
        Assert.Equal(("2026-12-15", "present", true, "st1"), (request.Date, request.Status, request.OnlyUnmarked, request.StoreId));
        Assert.Null(request.StaffIds);
        Assert.Empty(_asked);
        Assert.Equal("1 marked present", vm.StatusMessage);
        Assert.Equal(2, _board.DayLoads.Count);
        Assert.Equal(1, _changed);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Mark_all_present_asks_and_includes_the_absent(bool answer, int sent)
    {
        _answer = answer;
        var vm = await ShownAsync();

        await vm.MarkAllPresentCommand.ExecuteAsync(null);

        Assert.Contains("all 14 people", _asked.Single().Message);
        Assert.Equal(sent, _board.Bulks.Count);
        if (sent > 0) Assert.False(_board.Bulks[0].OnlyUnmarked);
    }

    [Fact]
    public async Task With_a_search_only_the_people_shown_are_marked()
    {
        var vm = await ShownAsync(search: "patil");

        await vm.MarkAllPresentCommand.ExecuteAsync(null);

        Assert.Contains("the 2 people shown", _asked.Single().Message);
        Assert.Equal(new[] { "1", "7" }, _board.Bulks.Single().StaffIds);
    }

    [Fact]
    public async Task People_who_could_not_be_marked_are_listed()
    {
        _board.Result = new AttendanceBulkResult
        {
            Changed = 3, Skipped = 1,
            Failed = { new AttendanceBulkFailure { StaffId = "3", Name = "Chetan More", Message = "Cash session is closed." } },
        };
        var vm = await ShownAsync();

        await vm.MarkRestPresentCommand.ExecuteAsync(null);

        Assert.Equal("3 marked present · 1 left as they were · 1 failed", vm.StatusMessage);
        Assert.Contains("• Chetan More: Cash session is closed.", _warnings.Single());
    }

    [Fact]
    public async Task Check_out_all_asks_with_the_number_checked_in()
    {
        var vm = await ShownAsync("st1");

        await vm.CheckOutAllCommand.ExecuteAsync(null);

        Assert.Equal("Check out all 4 people who are checked in?", _asked.Single().Message);
        Assert.Equal("st1", _board.CheckOutAlls.Single());
        Assert.Equal("1 checked out", vm.StatusMessage);
    }

    [Fact]
    public async Task A_stale_day_reply_is_dropped()
    {
        var slow = new TaskCompletionSource<AttendanceTodayBoard>();
        _board.OnDay = (_, store) => store == "slow"
            ? slow.Task
            : Task.FromResult(new AttendanceTodayBoard { Rows = { Sample.Row("99", "Only One") } });
        var vm = new StaffAttendanceTabViewModel(_board, _staff, _rights, new FakeExporter(), () => _today);

        var first = vm.ShowAsync(new StaffHubFilter("slow", ""));
        await vm.ShowAsync(new StaffHubFilter("fast", ""));
        slow.SetResult(Sample.Board());
        await first;

        Assert.Equal("Only One", vm.Lines.Single().Name);
    }

    [Fact]
    public async Task A_failed_load_says_so()
    {
        _board.OnDay = (_, _) => Task.FromException<AttendanceTodayBoard>(new InvalidOperationException("No connection"));

        var vm = await ShownAsync();

        Assert.Equal("Could not load attendance: No connection", vm.LoadError);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task The_timer_refreshes_only_todays_board()
    {
        var vm = await ShownAsync();
        await vm.AutoRefreshAsync();
        Assert.Equal(2, _board.DayLoads.Count);

        vm.PrevDayCommand.Execute(null);
        await vm.AutoRefreshAsync();
        Assert.Equal(3, _board.DayLoads.Count);

        vm.GoTodayCommand.Execute(null);
        await vm.ShowMonthCommand.ExecuteAsync(null);
        var loads = _board.DayLoads.Count;
        await vm.AutoRefreshAsync();
        Assert.Equal(loads, _board.DayLoads.Count);
    }

    [Fact]
    public async Task Today_moves_on_when_the_date_changes()
    {
        var vm = await ShownAsync();

        _today = Sample.Today.AddDays(1);
        await vm.AutoRefreshAsync();

        Assert.Equal(_today, vm.Date);
        Assert.Equal(_today, _board.DayLoads[^1].Date);
    }

    [Theory]
    [InlineData("chetan", 1)]
    [InlineData("patil", 1)] // two match, only one is still waiting
    [InlineData("an", 0)] // several people are waiting
    [InlineData("", 0)]
    public async Task Enter_in_search_marks_only_a_single_match(string search, int saved)
    {
        var vm = await ShownAsync(search: search);

        var marked = await vm.MarkSingleMatchAsync();

        Assert.Equal(saved == 1, marked);
        Assert.Equal(saved, _staff.Marks.Count);
    }

    // ── Month ───────────────────────────────────────────────────────
    private async Task<StaffAttendanceTabViewModel> MonthAsync()
    {
        var vm = await ShownAsync();
        await vm.ShowMonthCommand.ExecuteAsync(null);
        return vm;
    }

    [Fact]
    public async Task The_register_has_every_day_with_P_A_or_blank()
    {
        var vm = await MonthAsync();

        Assert.Equal((new DateTime(2026, 12, 1), (string?)null), _board.RegisterLoads.Single());
        Assert.Equal(31, vm.Days.Count);
        Assert.Equal(14, vm.Register.Count);
        var first = vm.Register[0];
        Assert.Equal("P", first.Cells[0].Code);
        Assert.Equal("A", first.Cells[6].Code);
        Assert.Equal(string.Empty, first.Cells[10].Code);  // not marked
        Assert.Equal(string.Empty, first.Cells[20].Code);  // still to come
        Assert.True(vm.Register[2].Cells[0].IsOutside);    // not joined yet
        Assert.False(vm.Register[3].Cells[0].CanCorrect);  // has left
        Assert.False(first.Cells[14].CanCorrect);          // today is changed on the Day view
        Assert.False(vm.NextMonthCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task A_click_on_a_past_day_switches_it_after_asking(bool answer, int saved)
    {
        _answer = answer;
        var vm = await MonthAsync();

        await vm.CorrectCellCommand.ExecuteAsync(vm.Register[0].Cells[0]);

        Assert.Equal("Mark 01-Dec as Absent for Asha Patil?", _asked.Single().Message);
        Assert.Equal(saved, _staff.Marks.Count);
        Assert.Equal(1 + saved, _board.RegisterLoads.Count);
        Assert.Equal(saved, _changed);
    }

    [Fact]
    public async Task Without_create_right_the_register_is_read_only()
    {
        _rights.Deny(Module, PermissionAction.Create);
        var vm = await MonthAsync();

        await vm.CorrectCellCommand.ExecuteAsync(vm.Register[0].Cells[0]);

        Assert.False(vm.Register[0].Cells[0].CanCorrect);
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task The_previous_month_is_asked_for()
    {
        var vm = await MonthAsync();

        vm.PrevMonthCommand.Execute(null);
        await vm.Loading;

        Assert.Equal(new DateTime(2026, 11, 1), _board.RegisterLoads[^1].Month);
        Assert.Equal(30, vm.Days.Count);
    }

    [Fact]
    public async Task The_register_exports_a_column_per_day_with_totals()
    {
        IExportableList vm = await MonthAsync();

        vm.BeginExport();
        var page = await vm.FetchExportPageAsync(1, 100, default);

        Assert.Equal(2 + 31 + 2, vm.ExportColumns.Count);
        Assert.Equal(14, page.Rows.Count);
        Assert.Equal("A", vm.ExportColumns[2 + 6].Value(page.Rows[0]));
        Assert.True(vm.CanExport);
        _rights.Deny(Module, PermissionAction.Export);
        Assert.False(vm.CanExport);
    }
}
