using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

/// <summary>
/// Staff attendance. "Today" is a two-column board (not checked in / checked in) marked with one
/// click; "History" is the filtered, exportable record list with the monthly matrix.
/// </summary>
public partial class StaffAttendanceViewModel : BaseViewModel, IExportableList
{
    private readonly IStaffService _staffService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly IStoreService _storeService;
    private readonly IAuthService _authService;

    private const int PageSize = 50;
    private const int StaffPickerSize = 200;
    public const int TodayTab = 0;
    public const int HistoryTab = 1;

    private bool _initialized;

    // ── Today board ─────────────────────────────────────────────────
    private List<AttendanceBoardRow> _boardRows = new();
    private readonly HashSet<string> _busyStaff = new();
    private int _boardVersion;
    private int _boardLoads;

    [ObservableProperty] private int _selectedTabIndex = TodayTab;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TodayTitle))]
    private DateTime _boardDate = IstDateTime.Today;
    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private bool _showStorePicker;
    [ObservableProperty] private string _boardSearch = string.Empty;
    [ObservableProperty] private bool _isBoardLoading;
    [ObservableProperty] private string _boardError = string.Empty;

    [ObservableProperty] private int _notMarkedCount;
    [ObservableProperty] private int _absentCount;
    [ObservableProperty] private int _checkedInCount;
    [ObservableProperty] private int _checkedOutCount;
    [ObservableProperty] private string _notCheckedInEmptyText = string.Empty;
    [ObservableProperty] private string _checkedInEmptyText = string.Empty;

    public ObservableCollection<AttendanceBoardRow> NotCheckedIn { get; } = new();
    public ObservableCollection<AttendanceBoardRow> CheckedIn { get; } = new();
    public ObservableCollection<Store> Stores { get; } = new();

    public string TodayTitle => BoardDate.ToString("ddd dd-MMM-yyyy", CultureInfo.InvariantCulture);

    // ── History list / filter / pagination ──────────────────────────
    [ObservableProperty] private Staff? _filterStaff;
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private DateTime? _filterStartDate = IstDateTime.Today.AddDays(-7);
    [ObservableProperty] private DateTime? _filterEndDate = IstDateTime.Today;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<StaffAttendance> Records { get; } = new();
    public ObservableCollection<Staff> StaffList { get; } = new();
    public ObservableCollection<Staff> StaffFilters { get; } = new();
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.StaffAttendance);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffAttendance);
    /// <summary>Undoing a check-in posts a new mark, so it needs both rights.</summary>
    public bool CanUndo => CanCreate && CanUpdate;
    /// <summary>Monthly matrix needs attendance READ (the server still limits non-managers to their own rows).</summary>
    public bool CanViewMonth => _permissions.CanRead(AppModules.StaffAttendance);

    /// <summary>Raised with a ready matrix view model; the view opens the monthly attendance window.</summary>
    public event Action<StaffAttendanceMonthViewModel>? MonthViewRequested;

    /// <summary>Yes / no question (message, title); replaceable so the flow can be tested without a window.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    public StaffAttendanceViewModel(IStaffService staffService, IPermissionService permissions, ITabularExportService exporter,
        IStoreService storeService, IAuthService authService)
    {
        _staffService = staffService;
        _permissions = permissions;
        _exporter = exporter;
        _storeService = storeService;
        _authService = authService;

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.AttendanceStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (!_initialized)
        {
            await LoadStoresAsync();
            _initialized = true;
        }
        // History may have been opened while the stores were still loading.
        if (SelectedTabIndex == HistoryTab) await OpenHistoryAsync();
        await LoadBoardAsync();
    }

    // Head office (no store on the user) picks a store; store users are fixed by the server.
    private async Task LoadStoresAsync()
    {
        ShowStorePicker = string.IsNullOrEmpty(_authService.CurrentUser?.StoreId);
        if (!ShowStorePicker) return;
        try
        {
            var stores = await _storeService.GetAllAsync();
            Stores.Clear();
            Stores.Add(new Store { Id = string.Empty, Name = "— All Stores —" });
            Stores.Add(new Store { Id = "null", Name = "— Central (no store) —" });
            foreach (var s in stores) Stores.Add(s);
            SelectedStore = Stores[0];
        }
        catch { ShowStorePicker = false; /* the board still loads for all stores */ }
    }

    private string? BoardStoreId => string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (_initialized) _ = LoadBoardAsync();
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (!_initialized) return;
        _ = value == HistoryTab ? OpenHistoryAsync() : LoadBoardAsync();
    }

    partial void OnBoardSearchChanged(string value) => ArrangeBoard();

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RefreshBoardAsync() => LoadBoardAsync();

    /// <summary>Timer refresh: skipped while a row is being saved.</summary>
    public Task AutoRefreshAsync() =>
        _initialized && SelectedTabIndex == TodayTab && _busyStaff.Count == 0 ? LoadBoardAsync() : Task.CompletedTask;

    public async Task LoadBoardAsync()
    {
        var version = ++_boardVersion;
        _boardLoads++;
        IsBoardLoading = true;
        try
        {
            var result = await _staffService.GetAttendanceTodayAsync(BoardStoreId);
            if (version != _boardVersion) return;
            if (!result.Success || result.Data == null)
            {
                BoardError = result.Message.Length > 0 ? result.Message : "Could not load today's attendance.";
                return;
            }

            BoardError = string.Empty;
            BoardDate = AttendanceDayCodes.ParseDayKey(result.Data.Date) ?? IstDateTime.Today;
            _boardRows = result.Data.Rows;
            foreach (var row in _boardRows) row.IsBusy = _busyStaff.Contains(row.Staff.Id);
            ArrangeBoard();
        }
        catch (Exception ex)
        {
            if (version == _boardVersion) BoardError = $"Could not load today's attendance: {ex.Message}";
        }
        finally { IsBoardLoading = --_boardLoads > 0; }
    }

    // Splits the rows into the two columns (search applied) and recounts.
    private void ArrangeBoard()
    {
        var term = BoardSearch.Trim();
        var visible = _boardRows.Where(r => term.Length == 0
            || r.Staff.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || r.Staff.StaffCode.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();

        Sync(NotCheckedIn, visible.Where(r => !r.IsInList).ToList());
        // Still in first, already gone home last (both keep the server's name order).
        Sync(CheckedIn, visible.Where(r => r.IsInList).OrderBy(r => r.IsCheckedOut).ToList());

        NotMarkedCount = _boardRows.Count(r => r.State == AttendanceBoardRow.NotMarked);
        AbsentCount = _boardRows.Count(r => r.IsAbsent);
        CheckedInCount = _boardRows.Count(r => r.State == AttendanceBoardRow.CheckedIn);
        CheckedOutCount = _boardRows.Count(r => r.IsCheckedOut);

        NotCheckedInEmptyText = NotCheckedIn.Count > 0 ? string.Empty
            : term.Length > 0 ? "No match."
            : _boardRows.Count == 0 ? "No active staff to mark."
            : "Everyone is checked in. 🎉";
        CheckedInEmptyText = CheckedIn.Count > 0 ? string.Empty
            : term.Length > 0 ? "No match."
            : "Nobody has checked in yet.";
    }

    // Moves only what changed, so the lists do not jump back to the top after every click.
    private static void Sync(ObservableCollection<AttendanceBoardRow> target, IReadOnlyList<AttendanceBoardRow> desired)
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

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task MarkPresentAsync(AttendanceBoardRow? row) =>
        row == null || !CanCreate ? Task.CompletedTask : MarkAsync(row, AttendanceDayCodes.Present);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task MarkAbsentAsync(AttendanceBoardRow? row) =>
        row == null || !CanCreate ? Task.CompletedTask : MarkAsync(row, AttendanceDayCodes.Absent);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task UndoToAbsentAsync(AttendanceBoardRow? row)
    {
        if (row == null || !CanUndo || row.IsBusy) return Task.CompletedTask;
        return Confirm($"Undo check-in for {row.Staff.Name}?\nThey will be marked Absent today and the in / out times are cleared.", "Mark Absent")
            ? MarkAsync(row, AttendanceDayCodes.Absent)
            : Task.CompletedTask;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CheckOutAsync(AttendanceBoardRow? row)
    {
        if (row == null || !CanUpdate || row.IsBusy || !row.CanCheckOut) return Task.CompletedTask;
        return Confirm($"Check out {row.Staff.Name} now?", "Check Out")
            ? SaveRowAsync(row, () => _staffService.CheckOutAsync(new CheckOutRequest { StaffId = row.Staff.Id }), "Check-out failed.")
            : Task.CompletedTask;
    }

    private Task MarkAsync(AttendanceBoardRow row, string status) =>
        SaveRowAsync(row,
            () => _staffService.MarkAttendanceAsync(new MarkAttendanceRequest { StaffId = row.Staff.Id, Status = status }),
            "Failed to record attendance.");

    /// <summary>One request per row at a time; the row is updated from the response (no full reload).</summary>
    private async Task SaveRowAsync(AttendanceBoardRow row, Func<Task<ApiResponse<StaffAttendance>>> call, string failure)
    {
        var staffId = row.Staff.Id;
        if (!_busyStaff.Add(staffId)) return;
        row.IsBusy = true;
        var saved = false;
        try
        {
            var result = await call();
            if (result.Success && result.Data != null)
            {
                saved = true;
                _boardVersion++; // a load that started before this save is out of date
                Current(staffId)?.Apply(result.Data);
            }
            else SetError(result.Message.Length > 0 ? result.Message : failure);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally
        {
            _busyStaff.Remove(staffId);
            row.IsBusy = false;
            if (Current(staffId) is { } current) current.IsBusy = false;
            ArrangeBoard();
        }
        // A refused request usually means the board is stale (e.g. the staff member just left).
        if (!saved) await LoadBoardAsync();
    }

    private AttendanceBoardRow? Current(string staffId) => _boardRows.FirstOrDefault(r => r.Staff.Id == staffId);

    /// <summary>Enter in the search box: exactly one person waiting means "Present".</summary>
    [RelayCommand]
    private async Task MarkSingleMatchAsync()
    {
        if (!CanCreate || BoardSearch.Trim().Length == 0 || NotCheckedIn.Count != 1) return;
        var row = NotCheckedIn[0];
        await MarkPresentAsync(row);
        if (row.IsInList || Current(row.Staff.Id)?.IsInList == true) BoardSearch = string.Empty;
    }

    // ── History tab ─────────────────────────────────────────────────
    private async Task OpenHistoryAsync()
    {
        await LoadStaffAsync();
        await LoadRecordsAsync();
    }

    private async Task LoadStaffAsync()
    {
        try
        {
            var keep = FilterStaff?.Id;
            var paged = await _staffService.GetPagedAsync(1, StaffPickerSize, status: StaffEnums.StaffActive);
            StaffList.Clear();
            StaffFilters.Clear();
            StaffFilters.Add(new Staff { Id = string.Empty, Name = "— All Staff —" });
            foreach (var s in paged.Items) { StaffList.Add(s); StaffFilters.Add(s); }
            FilterStaff = StaffFilters.FirstOrDefault(s => s.Id == keep) ?? StaffFilters.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    // Only today's checked-in row without a check-out can be checked out (server rule).
    private static bool CanCheckOutRecord(StaffAttendance? record) => record?.CanCheckOut == true;

    [RelayCommand(CanExecute = nameof(CanCheckOutRecord))]
    private async Task CheckOutRecordAsync(StaffAttendance? record)
    {
        if (record?.StaffRef == null || !record.StaffRef.HasValue) return;
        if (!CanUpdate) { SetError("You don't have permission to check out staff."); return; }
        if (!Confirm($"Check out {record.StaffName} now?", "Check Out")) return;

        SetBusy(true, "Checking out…");
        try
        {
            var result = await _staffService.CheckOutAsync(new CheckOutRequest { StaffId = record.StaffRef.Id });
            if (result.Success) { SetBusy(false, "Checked out."); await LoadRecordsAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Check-out failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    /// <summary>Opens the monthly matrix for the row's staff (resolved from the loaded staff list).</summary>
    [RelayCommand]
    private void OpenMonthView(StaffAttendance? record)
    {
        if (!CanViewMonth || record?.StaffRef == null || !record.StaffRef.HasValue) return;
        var staff = StaffList.FirstOrDefault(s => s.Id == record.StaffRef.Id) ?? StaffFromRecord(record);
        MonthViewRequested?.Invoke(new StaffAttendanceMonthViewModel(_staffService, staff, canCorrect: CanCreate));
    }

    // Staff outside the active list have left: build what the matrix needs from the row.
    private static Staff StaffFromRecord(StaffAttendance record) => new()
    {
        Id = record.StaffRef!.Id,
        Name = record.StaffRef.Name,
        StaffCode = record.StaffRef.StaffCode,
        Role = record.StaffRef.Role,
        StoreRef = record.StoreRef,
        Status = "inactive",
    };

    /// <summary>Days may have been corrected in the matrix.</summary>
    public Task ReloadHistoryAsync() => LoadRecordsAsync();

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadRecordsAsync(); }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadRecordsAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadRecordsAsync();
    }

    private async Task LoadRecordsAsync()
    {
        SetBusy(true, "Loading attendance…");
        try
        {
            var paged = await FetchRecordsAsync(CurrentPage, PageSize);
            Records.Clear();
            foreach (var r in paged.Items) Records.Add(r);
            TotalCount = paged.TotalCount;
            TotalPages = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    private Task<PagedResponse<StaffAttendance>> FetchRecordsAsync(int page, int pageSize) =>
        _staffService.GetAttendanceAsync(
            page, pageSize,
            staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
            status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
            startDate: FilterStartDate?.ToString("yyyy-MM-dd"),
            endDate: FilterEndDate?.ToString("yyyy-MM-dd"));

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.StaffAttendance);

    public string ExportTitle => "Staff Attendance";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffAttendance>()
        .Text("Date", a => a.DateLabel)
        .Text("Staff", a => a.StaffName)
        .Text("Status", a => a.StatusLabel)
        .Text("Check In", a => a.CheckInLabel)
        .Text("Check Out", a => a.CheckOutLabel)
        .Text("Worked", a => a.WorkedLabel)
        .Text("Notes", a => a.Notes)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!string.IsNullOrEmpty(FilterStaff?.Id)) list.Add(("Staff", FilterStaff.Name));
        if (!string.IsNullOrEmpty(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
        if (FilterStartDate.HasValue) list.Add(("From", FilterStartDate.Value.ToString("dd-MM-yyyy")));
        if (FilterEndDate.HasValue) list.Add(("To", FilterEndDate.Value.ToString("dd-MM-yyyy")));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var paged = await FetchRecordsAsync(page, pageSize);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
