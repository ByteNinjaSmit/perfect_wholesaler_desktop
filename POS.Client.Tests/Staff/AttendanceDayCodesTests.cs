using System.Reflection;
using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using Xunit;
using StaffModel = POS.Client.Models.Staff;

namespace POS.Client.Tests.Staff;

public class AttendanceDayCodesTests
{
    private static readonly DateTime Today = new(2026, 12, 3);

    [Theory]
    [InlineData("present", "P", "Present")]
    [InlineData("absent", "A", "Absent")]
    [InlineData("half_day", "P", "Present")]
    [InlineData("leave", "A", "Absent")]
    [InlineData("holiday", "A", "Absent")]
    [InlineData("week_off", "A", "Absent")]
    [InlineData("unmarked", "–", "Not marked")]
    [InlineData("not_joined", "·", "Before joining")]
    [InlineData("left", "×", "Left")]
    [InlineData("future", "", "Not marked yet")]
    public void For_MapsStatusToCodeAndLabel(string status, string code, string label)
    {
        var c = AttendanceDayCodes.For(status);
        Assert.Equal(code, c.Code);
        Assert.Equal(label, c.Label);
    }

    [Fact]
    public void For_UnknownStatus_CountsAsAbsent()
        => Assert.Equal("A", AttendanceDayCodes.For("sick").Code);

    [Theory]
    [InlineData("present", "present")]
    [InlineData("half_day", "present")]
    [InlineData("absent", "absent")]
    [InlineData("leave", "absent")]
    [InlineData("week_off", "absent")]
    public void Normalize_LeavesOnlyPresentOrAbsent(string recorded, string expected)
        => Assert.Equal(expected, AttendanceDayCodes.Normalize(recorded));

    [Fact]
    public void BuildRow_AllowsCorrectionOnlyForPastEmployedDays()
    {
        var row = AttendanceMatrixBuilder.BuildRow("s1", "Ravi", new DateTime(2026, 12, 1), null,
            joiningDate: new DateTime(2026, 12, 2), today: new DateTime(2026, 12, 5),
            exitDate: new DateTime(2026, 12, 3), allowCorrection: true);

        Assert.False(row.Cells[0].CanCorrect);                          // before joining
        Assert.True(row.Cells[1].CanCorrect);
        Assert.True(row.Cells[2].CanCorrect);                           // leaving day
        Assert.False(row.Cells[3].CanCorrect);                          // after leaving
        Assert.Equal(AttendanceDayCodes.Left, row.Cells[3].Status);
        Assert.False(row.Cells[4].CanCorrect);                          // today
    }

    [Theory]
    [InlineData(2026, 2, 28)]
    [InlineData(2028, 2, 29)]
    [InlineData(2026, 4, 30)]
    [InlineData(2026, 12, 31)]
    public void MonthDays_FollowsDaysInMonth(int year, int month, int expected)
    {
        var days = AttendanceDayCodes.MonthDays(new DateTime(year, month, 17));
        Assert.Equal(expected, days.Count);
        Assert.Equal(new DateTime(year, month, 1), days[0]);
        Assert.Equal(new DateTime(year, month, expected), days[^1]);
    }

    [Fact]
    public void BuildHeaders_AreDayAndWeekday()
    {
        var headers = AttendanceMatrixBuilder.BuildHeaders(new DateTime(2026, 6, 1));
        Assert.Equal(30, headers.Count);
        Assert.Equal("05 Fri", headers[4].Text);
        Assert.Equal(4, headers[4].Index);
        Assert.True(headers[6].IsSunday); // 7 Jun 2026
    }

    [Theory]
    [InlineData("2026-12-05T00:00:00.000Z", "2026-12-05")]
    [InlineData("2026-12-05", "2026-12-05")]
    [InlineData("bad", null)]
    [InlineData(null, null)]
    public void DayKey_UsesDatePrefix(string? iso, string? expected)
        => Assert.Equal(expected, AttendanceDayCodes.DayKey(iso));

    [Fact]
    public void Classify_RecordWins_ThenFuture_NotJoined_Unmarked()
    {
        var joined = new DateTime(2026, 11, 10);
        Assert.Equal("absent", AttendanceDayCodes.Classify(new DateTime(2026, 11, 5), "leave", joined, Today));
        Assert.Equal(AttendanceDayCodes.Future, AttendanceDayCodes.Classify(new DateTime(2026, 12, 4), null, joined, Today));
        Assert.Equal(AttendanceDayCodes.Future, AttendanceDayCodes.Classify(Today, null, joined, Today));
        Assert.Equal(AttendanceDayCodes.NotJoined, AttendanceDayCodes.Classify(new DateTime(2026, 11, 9), null, joined, Today));
        Assert.Equal(AttendanceDayCodes.Unmarked, AttendanceDayCodes.Classify(new DateTime(2026, 11, 10), null, joined, Today));
    }

    [Fact]
    public void BuildRow_PlacesRecordsByDatePrefix_AndClassifiesTheRest()
    {
        var records = new[]
        {
            new StaffAttendance { Date = "2026-11-12T00:00:00.000Z", Status = "present" },
            new StaffAttendance { Date = "2026-11-13T00:00:00.000Z", Status = "absent" },
        };
        var row = AttendanceMatrixBuilder.BuildRow("s1", "Ravi", new DateTime(2026, 11, 1), records,
            joiningDate: new DateTime(2026, 11, 10), today: Today);

        Assert.Equal(30, row.Cells.Count);
        Assert.Equal(AttendanceDayCodes.NotJoined, row.Cells[8].Status);   // 9 Nov
        Assert.Equal(AttendanceDayCodes.Unmarked, row.Cells[9].Status);    // 10 Nov
        Assert.Equal("present", row.Cells[11].Status);                     // 12 Nov
        Assert.Equal("absent", row.Cells[12].Status);                      // 13 Nov

        var counts = AttendanceMatrixBuilder.CountByStatus(row.Cells);
        Assert.Equal(9, counts[AttendanceDayCodes.NotJoined]);
        Assert.Equal(19, counts[AttendanceDayCodes.Unmarked]);
    }

    [Fact]
    public void PreviewDays_ParseListIntoChips_ToleratingMissingList()
    {
        const string json = "{\"present\":1,\"unmarked\":1,\"elapsed\":2,\"list\":[{\"date\":\"2026-12-02\",\"status\":\"unmarked\"},{\"date\":\"2026-12-01\",\"status\":\"present\"}]}";
        var days = JsonSerializer.Deserialize<SalaryPreviewDays>(json)!;

        Assert.True(days.HasCells);
        Assert.Equal(new[] { 1, 2 }, days.Cells.Select(c => c.Day));
        Assert.Equal(new[] { "P", "–" }, days.Cells.Select(c => c.Code));
        Assert.Equal(days.Unmarked, days.Cells.Count(c => c.Status == AttendanceDayCodes.Unmarked));

        var legacy = JsonSerializer.Deserialize<SalaryPreviewDays>("{\"present\":3,\"elapsed\":3}")!;
        Assert.False(legacy.HasCells);
    }

    [Fact]
    public void Cell_ToolTip_HasDateLabelAndTimes()
    {
        var cell = new AttendanceDayCell { Date = new DateTime(2026, 12, 1), Status = "present", CheckIn = "09:05 AM", CheckOut = "06:10 PM" };
        Assert.Equal("Tue, 01 Dec 2026 · Present\nIn 09:05 AM · Out 06:10 PM", cell.ToolTipText);
    }

    [Fact]
    public async Task MonthViewModel_LoadsMonthRange_AndBlocksNextPastCurrentMonth()
    {
        var fake = StaffServiceFake.Create(new[]
        {
            new StaffAttendance { Date = "2026-12-01T00:00:00.000Z", Status = "present" },
            new StaffAttendance { Date = "2026-12-02T00:00:00.000Z", Status = "half_day" },
        });
        var staff = new StaffModel { Id = "s1", Name = "Ravi", JoiningDate = "2026-01-01T00:00:00.000Z" };
        var vm = new StaffAttendanceMonthViewModel((IStaffService)fake, staff, () => Today);

        await vm.LoadAsync();

        var call = ((StaffServiceFake)fake).LastAttendanceCall!.Value;
        Assert.Equal("s1", call.StaffId);
        Assert.Equal("2026-12-01", call.Start);
        Assert.Equal("2026-12-31", call.End);
        Assert.Equal(31, vm.DayHeaders.Count);
        Assert.Single(vm.Rows);
        Assert.Equal(2, vm.PresentCount); // a legacy half day counts as present
        Assert.Equal(13, vm.MonthOptions.Count);
        Assert.False(vm.NextMonthCommand.CanExecute(null));

        vm.PrevMonthCommand.Execute(null);
        Assert.Equal(new DateTime(2026, 11, 1), vm.SelectedMonth);
        Assert.True(vm.NextMonthCommand.CanExecute(null));
    }

    /// <summary>Minimal IStaffService: only GetAttendanceAsync answers; the call's filters are recorded.</summary>
    public class StaffServiceFake : DispatchProxy
    {
        private IReadOnlyList<StaffAttendance> _items = Array.Empty<StaffAttendance>();
        public (string? StaffId, string? Start, string? End)? LastAttendanceCall { get; private set; }

        public static object Create(IReadOnlyList<StaffAttendance> items)
        {
            var proxy = Create<IStaffService, StaffServiceFake>();
            ((StaffServiceFake)(object)proxy)._items = items;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IStaffService.GetAttendanceAsync))
                throw new NotSupportedException(targetMethod?.Name);
            var p = targetMethod.GetParameters();
            string? Arg(string name) => args![Array.FindIndex(p, x => x.Name == name)] as string;
            LastAttendanceCall = (Arg("staffId"), Arg("startDate"), Arg("endDate"));
            return Task.FromResult(new PagedResponse<StaffAttendance>
            {
                Items = _items.ToList(), TotalCount = _items.Count, Page = 1, PageSize = 31,
            });
        }
    }
}
