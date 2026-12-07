using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>
/// Monthly attendance matrix for one staff member: one row, one coloured cell per
/// day of the chosen month. Reads the existing attendance list endpoint
/// (staffId + month range); server role / store scope rules apply as usual. Past days
/// of an active staff member can be clicked to switch Present / Absent (these days
/// decide the pay).
/// </summary>
public partial class StaffAttendanceMonthViewModel : BaseViewModel
{
    /// <summary>A month has at most 31 attendance rows per staff (unique per day).</summary>
    private const int MonthPageSize = 31;
    /// <summary>The picker lists the current month plus this many earlier months.</summary>
    private const int PastMonthsInPicker = 12;

    private readonly IStaffService _staffService;
    private readonly Func<DateTime> _today;
    private readonly bool _canCorrect;
    private int _loadVersion;
    private bool _correcting;

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    /// <summary>At least one day was corrected while the window was open.</summary>
    public bool Changed { get; private set; }

    /// <summary>Hint under the grid when days can be clicked.</summary>
    public string CorrectionHint => _canCorrect ? "Click a past day to switch it between Present and Absent." : string.Empty;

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
    [ObservableProperty] private int _unmarkedCount;

    public string MonthTitle => SelectedMonth.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Legend swatches (one sample cell per status).</summary>
    public IReadOnlyList<AttendanceDayCell> Legend { get; } =
        AttendanceDayCodes.LegendStatuses.Select(s => new AttendanceDayCell { Status = s }).ToList();

    private DateTime CurrentMonth => AttendanceDayCodes.MonthStart(_today());

    public StaffAttendanceMonthViewModel(IStaffService staffService, Staff staff, Func<DateTime>? today = null,
        bool canCorrect = false)
    {
        _staffService = staffService;
        Staff = staff;
        _canCorrect = canCorrect && staff.IsActive;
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

            Apply(month, BuildRow(month, paged.Items, _canCorrect));
        }
        catch (Exception ex)
        {
            if (version != _loadVersion) return;
            // Keep the day columns of the chosen month, with an empty row, and show why.
            Apply(month, BuildRow(month, null, allowCorrection: false));
            LoadError = $"Could not load attendance: {ex.Message}";
        }
        finally
        {
            if (version == _loadVersion) IsLoading = false;
        }
    }

    private AttendanceMatrixRow BuildRow(DateTime month, IEnumerable<StaffAttendance>? records, bool allowCorrection) =>
        AttendanceMatrixBuilder.BuildRow(Staff.Id, Staff.Name, month, records,
            AttendanceDayCodes.ParseDayKey(Staff.JoiningDate), _today(),
            AttendanceDayCodes.ParseDayKey(Staff.ExitDate), allowCorrection);

    /// <summary>Switches one past day between Present and Absent, after asking.</summary>
    [RelayCommand]
    private async Task CorrectDayAsync(AttendanceDayCell? cell)
    {
        if (cell is not { CanCorrect: true } || _correcting) return;
        var status = cell.Status == AttendanceDayCodes.Present ? AttendanceDayCodes.Absent : AttendanceDayCodes.Present;
        var question = $"Mark {cell.Date.ToString("dd-MMM", System.Globalization.CultureInfo.InvariantCulture)} as " +
                       $"{AttendanceDayCodes.For(status).Label} for {Staff.Name}?";
        if (!Confirm(question, "Correct Attendance")) return;

        _correcting = true;
        LoadError = string.Empty;
        try
        {
            var result = await _staffService.MarkAttendanceAsync(new MarkAttendanceRequest
            {
                StaffId = Staff.Id,
                Status = status,
                Date = AttendanceDayCodes.DayKey(cell.Date),
            });
            if (result.Success)
            {
                Changed = true;
                await LoadAsync();
            }
            else LoadError = result.Message.Length > 0 ? result.Message : "Could not correct the day.";
        }
        catch (Exception ex) { LoadError = $"Could not correct the day: {ex.Message}"; }
        finally { _correcting = false; }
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
        UnmarkedCount = Count(AttendanceDayCodes.Unmarked);
    }
}
