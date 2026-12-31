using System.Collections.ObjectModel;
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

/// <summary>
/// Attendance tab of the Staff screen. "Day" marks everyone for one day (today by default, past days can be
/// corrected); "Month" is the register of the whole team (see the Month part of this class).
/// </summary>
public partial class StaffAttendanceTabViewModel : BaseViewModel, IStaffHubTab
{
    private readonly IStaffAttendanceBoardService _board;
    private readonly IStaffService _staff;
    private readonly IPermissionService _permissions;
    private readonly Func<DateTime> _today;

    private StaffHubFilter _filter = new(null, string.Empty);
    private List<AttendanceBoardRow> _rows = new();
    private readonly Dictionary<string, StaffAttendanceLine> _lines = new();
    private readonly HashSet<string> _busy = new();
    private int _dayVersion;
    /// <summary>Stays on "today" when the date changes at midnight.</summary>
    private bool _followsToday = true;

    public event Action? Changed;

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;
    /// <summary>Who could not be marked (message, title); replaceable for tests.</summary>
    public Action<string, string> Warn { get; set; } = DialogService.Warning;

    public StaffAttendanceTabViewModel(IStaffAttendanceBoardService board, IStaffService staff,
        IPermissionService permissions, ITabularExportService exporter, Func<DateTime>? today = null)
    {
        _board = board;
        _staff = staff;
        _permissions = permissions;
        _exporter = exporter;
        _today = today ?? (() => IstDateTime.Today);
        _date = Today;
        _month = AttendanceDayCodes.MonthStart(Today);
    }

    public DateTime Today => _today().Date;

    // ── Day ─────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsToday), nameof(DayTitle), nameof(ShowCheckOutAll))]
    [NotifyCanExecuteChangedFor(nameof(NextDayCommand))]
    private DateTime _date;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDay), nameof(ShowDayBulk))]
    private bool _isMonth;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _loadError = string.Empty;
    [ObservableProperty] private bool _isBulkRunning;
    [ObservableProperty] private string _emptyText = string.Empty;

    [ObservableProperty] private int _presentCount;
    [ObservableProperty] private int _absentCount;
    [ObservableProperty] private int _notMarkedCount;
    [ObservableProperty] private int _checkedOutCount;

    public ObservableCollection<StaffAttendanceLine> Lines { get; } = new();

    public bool IsDay => !IsMonth;
    public bool IsToday => Date.Date == Today;
    public string DayTitle => (IsToday ? "Today · " : string.Empty) + Date.ToString("dddd, dd MMM yyyy", CultureInfo.InvariantCulture);

    public bool CanMark => _permissions.CanCreate(AppModules.StaffAttendance);
    private bool CanChange => _permissions.CanUpdate(AppModules.StaffAttendance);
    public bool ShowDayBulk => IsDay;
    public bool ShowMarkRest => CanMark;
    public bool ShowMarkAll => CanMark && CanChange;
    public bool ShowCheckOutAll => IsToday && CanChange;

    public bool HasUnmarked => !IsBulkRunning && Shown.Any(r => r.State == AttendanceBoardRow.NotMarked);
    public bool HasPeople => !IsBulkRunning && Shown.Any();
    public bool HasCheckedIn => !IsBulkRunning && _rows.Any(r => r.State == AttendanceBoardRow.CheckedIn);

    private AttendanceDayRights Rights => new(CanMark, CanMark && CanChange, CanChange, IsToday);

    // The people the search leaves on screen.
    private IEnumerable<AttendanceBoardRow> Shown => _rows.Where(r => Matches(r.Staff.Name, r.Staff.StaffCode));

    private bool Matches(string name, string code)
    {
        var term = _filter.Search.Trim();
        return term.Length == 0 || name.Contains(term, StringComparison.OrdinalIgnoreCase)
                                || code.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    public Task ShowAsync(StaffHubFilter filter)
    {
        var otherStore = filter.StoreId != _filter.StoreId;
        _filter = filter;
        if (otherStore)
        {
            _rows = new();
            _registerLines = new();
        }
        Arrange();
        ArrangeRegister();
        return RefreshAsync();
    }

    /// <summary>The load started by the last date, month or view change.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    public Task RefreshAsync()
    {
        if (_followsToday && !IsToday)
        {
            Date = Today; // loads the new day itself
            if (IsDay) return Loading;
        }
        return Loading = IsMonth ? LoadRegisterAsync() : LoadDayAsync();
    }

    [RelayCommand]
    private Task RetryAsync() => RefreshAsync();

    /// <summary>The 60 second refresh: only today's board, and never while something is being saved.</summary>
    public Task AutoRefreshAsync() =>
        IsDay && (IsToday || _followsToday) && _busy.Count == 0 && !IsBulkRunning ? RefreshAsync() : Task.CompletedTask;

    private async Task LoadDayAsync()
    {
        var version = ++_dayVersion;
        IsLoading = true;
        try
        {
            var board = await _board.GetDayAsync(Date, _filter.StoreId);
            if (version != _dayVersion) return;
            LoadError = string.Empty;
            _rows = board.Rows;
            foreach (var row in _rows) row.IsBusy = _busy.Contains(row.Staff.Id);
        }
        catch (Exception ex)
        {
            if (version != _dayVersion) return;
            LoadError = $"Could not load attendance: {ex.Message}";
        }
        finally
        {
            if (version == _dayVersion) IsLoading = false;
        }
        Arrange();
    }

    // Updates the lines on screen (search applied) and recounts.
    private void Arrange()
    {
        var shown = Shown.Select(LineOf).ToList();
        Sync(Lines, shown);

        PresentCount = _rows.Count(r => r.IsInList);
        AbsentCount = _rows.Count(r => r.IsAbsent);
        NotMarkedCount = _rows.Count(r => r.State == AttendanceBoardRow.NotMarked);
        CheckedOutCount = _rows.Count(r => r.IsCheckedOut);
        EmptyText = shown.Count > 0 || IsLoading || LoadError.Length > 0 ? string.Empty
            : _rows.Count == 0 ? "No staff to mark on this day." : "No match.";
        NotifyBulk();
    }

    private StaffAttendanceLine LineOf(AttendanceBoardRow row)
    {
        if (_lines.TryGetValue(row.Staff.Id, out var line)) line.Update(row, Rights);
        else _lines[row.Staff.Id] = line = new StaffAttendanceLine(row, Rights);
        return line;
    }

    // Moves only what changed, so the list does not jump back to the top after every click.
    private static void Sync<T>(ObservableCollection<T> target, IReadOnlyList<T> desired) where T : class
    {
        for (var i = target.Count - 1; i >= 0; i--)
            if (!desired.Contains(target[i])) target.RemoveAt(i);
        for (var i = 0; i < desired.Count; i++)
        {
            var at = target.IndexOf(desired[i]);
            if (at < 0) target.Insert(i, desired[i]);
            else if (at != i) target.Move(at, i);
        }
    }

    private void NotifyBulk()
    {
        OnPropertyChanged(nameof(HasUnmarked));
        OnPropertyChanged(nameof(HasPeople));
        OnPropertyChanged(nameof(HasCheckedIn));
    }

    // ── Day navigation ──────────────────────────────────────────────
    partial void OnDateChanged(DateTime value)
    {
        if (value.Date > Today || value != value.Date)
        {
            Date = value.Date > Today ? Today : value.Date;
            return;
        }
        _followsToday = IsToday;
        // Another day's marks must not show under this date while it loads.
        _rows = new();
        _lines.Clear();
        StatusMessage = string.Empty;
        Arrange();
        if (IsDay) Loading = LoadDayAsync();
    }

    [RelayCommand]
    private void PrevDay() => Date = Date.AddDays(-1);

    private bool CanGoNextDay() => Date.Date < Today;

    [RelayCommand(CanExecute = nameof(CanGoNextDay))]
    private void NextDay() => Date = Date.AddDays(1);

    [RelayCommand]
    private void GoToday() => Date = Today;

    [RelayCommand]
    private Task ShowDayAsync()
    {
        if (IsDay) return Task.CompletedTask;
        IsMonth = false;
        return Loading = LoadDayAsync();
    }

    [RelayCommand]
    private Task ShowMonthAsync()
    {
        if (IsMonth) return Task.CompletedTask;
        IsMonth = true;
        return Loading = LoadRegisterAsync();
    }

    // ── One person ──────────────────────────────────────────────────
    private string DayText => IsToday ? "today" : "on " + Date.ToString("dd-MMM", CultureInfo.InvariantCulture);

    private bool ConfirmCorrection(string name, DateTime day, string status) =>
        Confirm($"Mark {day.ToString("dd-MMM", CultureInfo.InvariantCulture)} as " +
                $"{AttendanceDayCodes.For(status).Label} for {name}?", StaffAttendanceConstants.CorrectTitle);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task MarkPresentAsync(StaffAttendanceLine? line)
    {
        if (line == null || !CanMark || !line.IsIdle || line.IsPresent || IsBulkRunning) return Task.CompletedTask;
        if (!IsToday && !ConfirmCorrection(line.Name, Date, AttendanceDayCodes.Present)) return Task.CompletedTask;
        return MarkAsync(line, AttendanceDayCodes.Present);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task MarkAbsentAsync(StaffAttendanceLine? line)
    {
        if (line == null || !CanMark || !line.IsIdle || line.IsAbsent || IsBulkRunning || !line.CanChooseAbsent)
            return Task.CompletedTask;
        if (!IsToday && !ConfirmCorrection(line.Name, Date, AttendanceDayCodes.Absent)) return Task.CompletedTask;
        if (IsToday && line.IsPresent && !Confirm(
                $"Undo check-in for {line.Name}?\nThey will be marked Absent today and the in / out times are cleared.",
                "Mark Absent"))
            return Task.CompletedTask;
        return MarkAsync(line, AttendanceDayCodes.Absent);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CheckOutAsync(StaffAttendanceLine? line)
    {
        if (line is not { ShowCheckOut: true, IsIdle: true } || IsBulkRunning) return Task.CompletedTask;
        return Confirm($"Check out {line.Name} now?", "Check Out")
            ? SaveLineAsync(line, () => _staff.CheckOutAsync(new CheckOutRequest { StaffId = line.StaffId }), "Check-out failed.")
            : Task.CompletedTask;
    }

    /// <summary>Exactly one searched person not yet present is marked Present; false when nobody was.</summary>
    public async Task<bool> MarkSingleMatchAsync()
    {
        if (!IsDay || !IsToday || _filter.Search.Trim().Length == 0) return false;
        var waiting = Lines.Where(l => !l.IsPresent).ToList();
        if (waiting.Count != 1) return false;
        await MarkPresentAsync(waiting[0]);
        return Current(waiting[0].StaffId)?.IsInList == true;
    }

    private Task MarkAsync(StaffAttendanceLine line, string status)
    {
        var day = IsToday ? null : AttendanceDayCodes.DayKey(Date);
        return SaveLineAsync(line, () => _staff.MarkAttendanceAsync(
            new MarkAttendanceRequest { StaffId = line.StaffId, Status = status, Date = day }),
            "Failed to record attendance.");
    }

    /// <summary>One request per person at a time; the line is updated from the reply (no full reload).</summary>
    private async Task SaveLineAsync(StaffAttendanceLine line, Func<Task<ApiResponse<StaffAttendance>>> call, string failure)
    {
        var staffId = line.StaffId;
        if (!_busy.Add(staffId)) return;
        var date = Date;
        line.Row.IsBusy = true;
        line.Refresh();
        var saved = false;
        try
        {
            var result = await call();
            if (result.Success && result.Data != null)
            {
                saved = true;
                if (Date == date)
                {
                    _dayVersion++; // a load that started before this save is out of date
                    IsLoading = false;
                    Current(staffId)?.Apply(result.Data);
                }
            }
            else SetError(result.Message.Length > 0 ? result.Message : failure);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally
        {
            _busy.Remove(staffId);
            line.Row.IsBusy = false;
            if (Current(staffId) is { } current) current.IsBusy = false;
            Arrange();
        }
        if (saved) Changed?.Invoke();
        // A refused request usually means the board is stale (e.g. the person just left).
        else await LoadDayAsync();
    }

    private AttendanceBoardRow? Current(string staffId) => _rows.FirstOrDefault(r => r.Staff.Id == staffId);

    // ── Everyone ────────────────────────────────────────────────────
    private bool IsSearching => _filter.Search.Trim().Length > 0;

    [RelayCommand]
    private Task MarkRestPresentAsync()
    {
        if (!CanMark) return Task.CompletedTask;
        var waiting = Shown.Where(r => r.State == AttendanceBoardRow.NotMarked).ToList();
        if (waiting.Count == 0) return Task.CompletedTask;
        // Past days decide pay, so changing them always asks.
        if (!IsToday && !Confirm($"Mark the {waiting.Count} people not marked {DayText} as Present?",
                StaffAttendanceConstants.CorrectTitle))
            return Task.CompletedTask;
        return MarkManyAsync(waiting, onlyUnmarked: true);
    }

    [RelayCommand]
    private Task MarkAllPresentAsync()
    {
        if (!ShowMarkAll) return Task.CompletedTask;
        var people = Shown.ToList();
        if (people.Count == 0) return Task.CompletedTask;
        var who = IsSearching ? $"the {people.Count} people shown" : $"all {people.Count} people";
        return Confirm($"Mark {who} Present {DayText}?\nPeople marked Absent are changed to Present too.", "Mark All Present")
            ? MarkManyAsync(people, onlyUnmarked: false)
            : Task.CompletedTask;
    }

    private Task MarkManyAsync(IReadOnlyList<AttendanceBoardRow> people, bool onlyUnmarked)
    {
        var request = new AttendanceBulkRequest
        {
            Date = AttendanceDayCodes.DayKey(Date),
            Status = AttendanceDayCodes.Present,
            OnlyUnmarked = onlyUnmarked,
            StaffIds = IsSearching ? people.Select(r => r.Staff.Id).ToList() : null,
            StoreId = _filter.StoreId,
        };
        return BulkAsync(() => _board.MarkBulkAsync(request), "marked present");
    }

    [RelayCommand]
    private Task CheckOutAllAsync()
    {
        if (!ShowCheckOutAll) return Task.CompletedTask;
        var count = _rows.Count(r => r.State == AttendanceBoardRow.CheckedIn);
        if (count == 0) return Task.CompletedTask;
        return Confirm($"Check out all {count} people who are checked in?", "Check Out All")
            ? BulkAsync(() => _board.CheckOutAllAsync(_filter.StoreId), "checked out")
            : Task.CompletedTask;
    }

    private Task BulkAsync(Func<Task<AttendanceBulkResult>> call, string done) => RunExclusiveAsync(async () =>
    {
        IsBulkRunning = true;
        NotifyBulk();
        StatusMessage = string.Empty;
        AttendanceBulkResult? result = null;
        try
        {
            result = await call();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { IsBulkRunning = false; }

        await LoadDayAsync();
        if (result == null) return;
        StatusMessage = Summary(result, done);
        if (result.Failed.Count > 0) Warn(Failures(result.Failed), "Attendance");
        if (result.Changed > 0) Changed?.Invoke();
    });

    private static string Summary(AttendanceBulkResult result, string done)
    {
        var parts = new List<string> { $"{result.Changed} {done}" };
        if (result.Skipped > 0) parts.Add($"{result.Skipped} left as they were");
        if (result.Failed.Count > 0) parts.Add($"{result.Failed.Count} failed");
        return string.Join(" · ", parts);
    }

    private static string Failures(IReadOnlyList<AttendanceBulkFailure> failed)
    {
        var lines = failed.Take(StaffAttendanceConstants.ListedFailures).Select(f => $"• {f.Name}: {f.Message}").ToList();
        if (failed.Count > lines.Count) lines.Add($"… and {failed.Count - lines.Count} more");
        return "Could not be done for:\n" + string.Join("\n", lines);
    }
}
