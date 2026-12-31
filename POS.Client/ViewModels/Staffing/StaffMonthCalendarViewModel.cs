using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>One square of the calendar; a blank one before the 1st has no day.</summary>
public sealed record CalendarSlot(AttendanceDayCell? Day, bool IsToday)
{
    public string Number => Day?.Day.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    public string Status => Day?.Status ?? string.Empty;
    public string Code => Status is AttendanceDayCodes.Present or AttendanceDayCodes.Absent ? Day!.Code : string.Empty;
    public bool HasDay => Day != null;
    public bool CanCorrect => Day?.CanCorrect == true;
    /// <summary>Before joining, after leaving or still to come.</summary>
    public bool IsOutside => !IsToday && Status is AttendanceDayCodes.NotJoined or AttendanceDayCodes.Left or AttendanceDayCodes.Future;
    public string? ToolTip => Day?.ToolTipText;
}

/// <summary>
/// One person's attendance as a month calendar (Monday first). Past days of an active person are corrected by
/// clicking them, after asking: these days decide the pay.
/// </summary>
public partial class StaffMonthCalendarViewModel : ObservableObject
{
    /// <summary>A month has at most 31 attendance records per person.</summary>
    private const int MonthRecords = 31;

    private readonly IStaffService _staffService;
    private readonly IPermissionService _permissions;
    private readonly Func<DateTime> _today;
    private Staff? _staff;
    private int _version;
    private bool _correcting;

    public event Action? Changed;

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    public StaffMonthCalendarViewModel(IStaffService staffService, IPermissionService permissions,
        Func<DateTime>? today = null)
    {
        _staffService = staffService;
        _permissions = permissions;
        _today = today ?? (() => IstDateTime.Today);
        _month = CurrentMonth;
    }

    public static IReadOnlyList<string> Weekdays { get; } = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle))]
    [NotifyCanExecuteChangedFor(nameof(PrevMonthCommand), nameof(NextMonthCommand))]
    private DateTime _month;

    [ObservableProperty] private IReadOnlyList<CalendarSlot> _slots = Array.Empty<CalendarSlot>();
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private int _presentCount;
    [ObservableProperty] private int _absentCount;
    [ObservableProperty] private int _notMarkedCount;

    public string MonthTitle => Month.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    public bool CanView => _permissions.CanRead(AppModules.StaffAttendance);
    private bool CanCorrectStaff => _staff is { IsActive: true } && _permissions.CanCreate(AppModules.StaffAttendance);
    public string Hint => CanCorrectStaff ? "Click a past day to correct it." : string.Empty;

    private DateTime CurrentMonth => AttendanceDayCodes.MonthStart(_today());

    public Task ShowAsync(Staff staff)
    {
        var other = _staff?.Id != staff.Id;
        _staff = staff;
        OnPropertyChanged(nameof(Hint));
        if (other)
        {
            // Someone who left opens on their last month.
            var last = staff.IsLeft ? AttendanceDayCodes.ParseDayKey(staff.ExitDate) : null;
            Month = last is { } day && day < _today() ? AttendanceDayCodes.MonthStart(day) : CurrentMonth;
            Show(Array.Empty<StaffAttendance>());
        }
        PrevMonthCommand.NotifyCanExecuteChanged();
        return LoadAsync();
    }

    private bool CanGoPrev() => AttendanceDayCodes.ParseDayKey(_staff?.JoiningDate) is not { } joined
                                || Month > AttendanceDayCodes.MonthStart(joined);

    private bool CanGoNext() => Month < CurrentMonth;

    [RelayCommand(CanExecute = nameof(CanGoPrev), AllowConcurrentExecutions = true)]
    private Task PrevMonthAsync() => MoveAsync(-1);

    [RelayCommand(CanExecute = nameof(CanGoNext), AllowConcurrentExecutions = true)]
    private Task NextMonthAsync() => MoveAsync(1);

    private Task MoveAsync(int months)
    {
        Month = Month.AddMonths(months);
        Show(Array.Empty<StaffAttendance>());
        return LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_staff == null || !CanView) return;
        var version = ++_version;
        var days = AttendanceDayCodes.MonthDays(Month);
        IsLoading = true;
        try
        {
            var paged = await _staffService.GetAttendanceAsync(1, MonthRecords, staffId: _staff.Id,
                startDate: AttendanceDayCodes.DayKey(days[0]), endDate: AttendanceDayCodes.DayKey(days[^1]));
            if (version != _version) return;
            ErrorMessage = string.Empty;
            Show(paged.Items);
        }
        catch (Exception ex)
        {
            if (version != _version) return;
            Show(Array.Empty<StaffAttendance>());
            ErrorMessage = $"Could not load attendance: {ex.Message}";
        }
        finally
        {
            if (version == _version) IsLoading = false;
        }
    }

    private void Show(IEnumerable<StaffAttendance> records)
    {
        var today = _today().Date;
        var row = AttendanceMatrixBuilder.BuildRow(_staff!.Id, _staff.Name, Month, records,
            AttendanceDayCodes.ParseDayKey(_staff.JoiningDate), today,
            AttendanceDayCodes.ParseDayKey(_staff.ExitDate), CanCorrectStaff);
        var blanks = ((int)Month.DayOfWeek + 6) % 7; // Monday first
        Slots = Enumerable.Repeat(new CalendarSlot(null, false), blanks)
            .Concat(row.Cells.Select(c => new CalendarSlot(c, c.Date == today)))
            .ToList();

        var counts = AttendanceMatrixBuilder.CountByStatus(row.Cells);
        PresentCount = counts.GetValueOrDefault(AttendanceDayCodes.Present);
        AbsentCount = counts.GetValueOrDefault(AttendanceDayCodes.Absent);
        NotMarkedCount = counts.GetValueOrDefault(AttendanceDayCodes.Unmarked);
    }

    /// <summary>Switches one past day between Present and Absent, after asking.</summary>
    [RelayCommand]
    private async Task CorrectDayAsync(CalendarSlot? slot)
    {
        if (slot is not { CanCorrect: true } || _staff == null || !CanCorrectStaff || _correcting) return;
        var day = slot.Day!;
        var status = day.Status == AttendanceDayCodes.Present ? AttendanceDayCodes.Absent : AttendanceDayCodes.Present;
        var question = $"Mark {day.Date.ToString("dd-MMM", CultureInfo.InvariantCulture)} as " +
                       $"{AttendanceDayCodes.For(status).Label} for {_staff.Name}?";
        if (!Confirm(question, StaffAttendanceConstants.CorrectTitle)) return;

        _correcting = true;
        ErrorMessage = string.Empty;
        var staff = _staff;
        try
        {
            var result = await _staffService.MarkAttendanceAsync(new MarkAttendanceRequest
            {
                StaffId = staff.Id,
                Status = status,
                Date = AttendanceDayCodes.DayKey(day.Date),
            });
            if (!result.Success)
            {
                ErrorMessage = result.Message.Length > 0 ? result.Message : "Could not correct the day.";
                return;
            }
            await LoadAsync();
            Changed?.Invoke();
        }
        catch (Exception ex) { ErrorMessage = $"Could not correct the day: {ex.Message}"; }
        finally { _correcting = false; }
    }
}
