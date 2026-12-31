using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>A day column of the register.</summary>
public sealed record RegisterDay(DateTime Date, bool IsToday)
{
    public int Number => Date.Day;
    public string Weekday => Date.ToString("ddd", CultureInfo.InvariantCulture)[..1];
    public bool IsSunday => Date.DayOfWeek == DayOfWeek.Sunday;
}

/// <summary>One cell of the register: P, A or blank.</summary>
public sealed record RegisterCell(RegisterLine Line, AttendanceDayCell Day, bool IsToday)
{
    public string Status => Day.Status;
    public string Code => Day.Status is AttendanceDayCodes.Present or AttendanceDayCodes.Absent ? Day.Code : string.Empty;
    public bool CanCorrect => Day.CanCorrect;
    /// <summary>Before joining, after leaving or still to come.</summary>
    public bool IsOutside => Day.Status is AttendanceDayCodes.NotJoined or AttendanceDayCodes.Left or AttendanceDayCodes.Future && !IsToday;
    public string ToolTip => $"{Line.Name}\n{Day.ToolTipText}";
}

/// <summary>One person's month.</summary>
public sealed class RegisterLine
{
    public required RegisterStaff Staff { get; init; }
    public string Name => Staff.Name;
    public string StaffCode => Staff.StaffCode;
    public bool IsLeft => Staff.Status != StaffEnums.StaffActive;
    public int Present { get; init; }
    public int Absent { get; init; }
    public IReadOnlyList<RegisterCell> Cells { get; set; } = Array.Empty<RegisterCell>();
}

// Month view: the register of everyone, corrected by clicking a past day, exportable.
public partial class StaffAttendanceTabViewModel : IExportableList
{
    private readonly ITabularExportService _exporter;
    private List<RegisterLine> _registerLines = new();
    private int _registerVersion;
    private bool _correcting;
    private IReadOnlyList<RegisterLine> _exportRows = Array.Empty<RegisterLine>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle), nameof(ExportPeriod))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime _month;

    [ObservableProperty] private bool _isRegisterLoading;
    [ObservableProperty] private string _registerError = string.Empty;
    [ObservableProperty] private string _registerEmptyText = string.Empty;
    [ObservableProperty] private IReadOnlyList<RegisterDay> _days = Array.Empty<RegisterDay>();

    public ObservableCollection<RegisterLine> Register { get; } = new();

    public string MonthTitle => StaffDates.Month(Month);
    public string CorrectionHint => CanMark ? "Click a past day to switch it between Present and Absent." : string.Empty;

    private DateTime CurrentMonth => AttendanceDayCodes.MonthStart(Today);

    partial void OnMonthChanged(DateTime value)
    {
        var month = AttendanceDayCodes.MonthStart(value);
        if (month > CurrentMonth) month = CurrentMonth;
        if (month != value) { Month = month; return; }
        _registerLines = new();
        ArrangeRegister();
        if (IsMonth) Loading = LoadRegisterAsync();
    }

    [RelayCommand]
    private void PrevMonth() => Month = Month.AddMonths(-1);

    private bool CanGoNextMonth() => Month < CurrentMonth;

    [RelayCommand(CanExecute = nameof(CanGoNextMonth))]
    private void NextMonth() => Month = Month.AddMonths(1);

    private async Task LoadRegisterAsync()
    {
        var version = ++_registerVersion;
        var month = Month;
        IsRegisterLoading = true;
        try
        {
            var register = await _board.GetRegisterAsync(month, _filter.StoreId);
            if (version != _registerVersion) return;
            RegisterError = string.Empty;
            _registerLines = register.Rows.Select(row => LineOf(month, row)).ToList();
        }
        catch (Exception ex)
        {
            if (version != _registerVersion) return;
            _registerLines = new();
            RegisterError = $"Could not load the register: {ex.Message}";
        }
        finally
        {
            if (version == _registerVersion) IsRegisterLoading = false;
        }
        ArrangeRegister();
    }

    private RegisterLine LineOf(DateTime month, RegisterRow row)
    {
        var line = new RegisterLine { Staff = row.Staff, Present = row.Present, Absent = row.Absent };
        var records = row.Marks.Select(m => new StaffAttendance { Date = m.Key, Status = m.Value });
        var days = AttendanceMatrixBuilder.BuildRow(row.Staff.Id, row.Staff.Name, month, records,
            AttendanceDayCodes.ParseDayKey(row.Staff.JoiningDate), Today,
            AttendanceDayCodes.ParseDayKey(row.Staff.ExitDate), allowCorrection: CanMark && !line.IsLeft);
        line.Cells = days.Cells.Select(d => new RegisterCell(line, d, d.Date == Today)).ToList();
        return line;
    }

    private void ArrangeRegister()
    {
        Days = AttendanceDayCodes.MonthDays(Month).Select(d => new RegisterDay(d, d == Today)).ToList();
        Register.Clear();
        foreach (var line in _registerLines.Where(l => Matches(l.Name, l.StaffCode))) Register.Add(line);
        RegisterEmptyText = Register.Count > 0 || IsRegisterLoading || RegisterError.Length > 0 ? string.Empty
            : _registerLines.Count == 0 ? "No staff in this month." : "No match.";
    }

    /// <summary>Switches one past day between Present and Absent, after asking.</summary>
    [RelayCommand]
    private async Task CorrectCellAsync(RegisterCell? cell)
    {
        if (cell is not { CanCorrect: true } || !CanMark || _correcting) return;
        var status = cell.Status == AttendanceDayCodes.Present ? AttendanceDayCodes.Absent : AttendanceDayCodes.Present;
        if (!ConfirmCorrection(cell.Line.Name, cell.Day.Date, status)) return;

        _correcting = true;
        try
        {
            var result = await _staff.MarkAttendanceAsync(new MarkAttendanceRequest
            {
                StaffId = cell.Line.Staff.Id,
                Status = status,
                Date = AttendanceDayCodes.DayKey(cell.Day.Date),
            });
            if (!result.Success)
            {
                SetError(result.Message.Length > 0 ? result.Message : "Could not correct the day.");
                return;
            }
            await LoadRegisterAsync();
            Changed?.Invoke();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { _correcting = false; }
    }

    // ── Export (Excel / PDF) ────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.StaffAttendance);
    public string ExportTitle => "Attendance Register";
    public (DateTime From, DateTime To)? ExportPeriod => (Month, Month.AddMonths(1).AddDays(-1));

    public IReadOnlyList<ExportColumn> ExportColumns
    {
        get
        {
            var columns = ExportColumnBuilder.For<RegisterLine>()
                .Text("Staff", l => l.Name)
                .Text("Code", l => l.StaffCode);
            for (var i = 0; i < Days.Count; i++)
            {
                var index = i;
                columns.Text(Days[i].Number.ToString(CultureInfo.InvariantCulture),
                    l => index < l.Cells.Count ? l.Cells[index].Code : string.Empty);
            }
            return columns.Integer("Present", l => l.Present, ExportTotal.Sum)
                .Integer("Absent", l => l.Absent, ExportTotal.Sum)
                .Build();
        }
    }

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)> { ("Month", MonthTitle) };
        if (IsSearching) list.Add(("Search", _filter.Search.Trim()));
        return list;
    }

    public void BeginExport() => _exportRows = Register.ToList();

    public Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct) =>
        Task.FromResult(new ExportPage(
            page == 1 ? _exportRows.Cast<object>().ToList() : new List<object>(), _exportRows.Count));

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
