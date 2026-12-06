using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Monthly attendance matrix for one staff member: one row, one coloured cell per
/// day of the chosen month. Reads the existing attendance list endpoint
/// (staffId + month range); server role / store scope rules apply as usual.
/// </summary>
public partial class StaffAttendanceMonthViewModel : BaseViewModel
{
    /// <summary>A month has at most 31 attendance rows per staff (unique per day).</summary>
    private const int MonthPageSize = 31;
    /// <summary>The picker lists the current month plus this many earlier months.</summary>
    private const int PastMonthsInPicker = 12;

    private readonly IStaffService _staffService;
    private readonly Func<DateTime> _today;
    private int _loadVersion;

    public Staff Staff { get; }
    public string StaffTitle => string.IsNullOrWhiteSpace(Staff.StaffCode) ? Staff.Name : $"{Staff.Name} ({Staff.StaffCode})";
    public string StaffSubtitle => string.Join("  ·  ", new[] { Staff.RoleLabel, Staff.StoreName }
        .Where(s => !string.IsNullOrWhiteSpace(s) && s != "—"));

    public ObservableCollection<AttendanceMonthOption> MonthOptions { get; } = new();
    public ObservableCollection<AttendanceMatrixRow> Rows { get; } = new();

    /// <summary>Day columns of the selected month (28–31); the window rebuilds its columns when this changes.</summary>
    [ObservableProperty] private IReadOnlyList<AttendanceDayHeader> _dayHeaders = Array.Empty<AttendanceDayHeader>();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    [NotifyPropertyChangedFor(nameof(MonthTitle))]
    private DateTime _selectedMonth;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _loadError = string.Empty;

    // ── Month summary ─────────────────────────────────────────────
    [ObservableProperty] private int _presentCount;
    [ObservableProperty] private int _absentCount;
    [ObservableProperty] private int _halfDayCount;
    [ObservableProperty] private int _leaveCount;
    [ObservableProperty] private int _offCount;
    [ObservableProperty] private int _unmarkedCount;

    public string MonthTitle => SelectedMonth.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Legend swatches (one sample cell per status).</summary>
    public IReadOnlyList<AttendanceDayCell> Legend { get; } =
        AttendanceDayCodes.LegendStatuses.Select(s => new AttendanceDayCell { Status = s }).ToList();

    private DateTime CurrentMonth => AttendanceDayCodes.MonthStart(_today());

    public StaffAttendanceMonthViewModel(IStaffService staffService, Staff staff, Func<DateTime>? today = null)
    {
        _staffService = staffService;
        Staff = staff;
        _today = today ?? (() => POS.Client.Helpers.IstDateTime.Today);

        var current = CurrentMonth;
        for (var i = 0; i <= PastMonthsInPicker; i++)
            MonthOptions.Add(new AttendanceMonthOption { Month = current.AddMonths(-i) });

        _selectedMonth = current;
        _dayHeaders = AttendanceMatrixBuilder.BuildHeaders(current);
    }

    // Any month change (picker / prev / next) reloads the grid.
    partial void OnSelectedMonthChanged(DateTime value)
    {
        var month = AttendanceDayCodes.MonthStart(value);
        if (month != value) { SelectedMonth = month; return; }
        if (month > CurrentMonth) { SelectedMonth = CurrentMonth; return; }
        EnsureMonthOption(month);
        _ = LoadAsync();
    }

    private void EnsureMonthOption(DateTime month)
    {
        if (MonthOptions.Any(o => o.Month == month)) return;
        var index = 0;
        while (index < MonthOptions.Count && MonthOptions[index].Month > month) index++;
        MonthOptions.Insert(index, new AttendanceMonthOption { Month = month });
    }

    [RelayCommand]
    public Task InitAsync() => LoadAsync();

    [RelayCommand]
    private void PrevMonth() => SelectedMonth = SelectedMonth.AddMonths(-1);

    private bool CanGoNext() => SelectedMonth < CurrentMonth;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextMonth() => SelectedMonth = SelectedMonth.AddMonths(1);

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    /// <summary>Fetches the month's records and rebuilds headers, the row and the counts. Stale responses are dropped.</summary>
    public async Task LoadAsync()
    {
        var version = ++_loadVersion;
        var month = SelectedMonth;
        var days = AttendanceDayCodes.MonthDays(month);

        IsLoading = true;
        LoadError = string.Empty;
        try
        {
            var paged = await _staffService.GetAttendanceAsync(
                1, MonthPageSize,
                staffId: Staff.Id,
                startDate: AttendanceDayCodes.DayKey(days[0]),
                endDate: AttendanceDayCodes.DayKey(days[^1]));
            if (version != _loadVersion) return;

            var row = AttendanceMatrixBuilder.BuildRow(
                Staff.Id, Staff.Name, month, paged.Items,
                AttendanceDayCodes.ParseDayKey(Staff.JoiningDate), _today());
            Apply(month, row);
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            // Keep the day columns of the chosen month, with an empty row, and show why.
            Apply(month, AttendanceMatrixBuilder.BuildRow(Staff.Id, Staff.Name, month, null,
                AttendanceDayCodes.ParseDayKey(Staff.JoiningDate), _today()));
            LoadError = $"Could not load attendance: {ex.Message}";
        }
        finally
        {
            if (version == _loadVersion) IsLoading = false;
        }
    }

    private void Apply(DateTime month, AttendanceMatrixRow row)
    {
        Rows.Clear();
        DayHeaders = AttendanceMatrixBuilder.BuildHeaders(month);
        Rows.Add(row);

        var counts = AttendanceMatrixBuilder.CountByStatus(row.Cells);
        int Count(string status) => counts.TryGetValue(status, out var n) ? n : 0;
        PresentCount = Count(AttendanceDayCodes.Present);
        AbsentCount = Count(AttendanceDayCodes.Absent);
        HalfDayCount = Count(AttendanceDayCodes.HalfDay);
        LeaveCount = Count(AttendanceDayCodes.Leave);
        OffCount = Count(AttendanceDayCodes.Holiday) + Count(AttendanceDayCodes.WeekOff);
        UnmarkedCount = Count(AttendanceDayCodes.Unmarked);
    }
}
