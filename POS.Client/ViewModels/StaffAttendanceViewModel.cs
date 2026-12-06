using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

public partial class StaffAttendanceViewModel : BaseViewModel, IExportableList
{
    private readonly IStaffService _staffService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 50;

    // ── Mark form ───────────────────────────────────────────────────
    [ObservableProperty] private Staff? _selectedStaff;
    [ObservableProperty] private StaffEnums.Option? _selectedStatus;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPastDate))]
    private DateTime _attendanceDate = POS.Client.Helpers.IstDateTime.Today;
    [ObservableProperty] private int _overtimeMinutes;

    /// <summary>
    /// Check-in / check-out times are stamped by the server. Only a past day has no
    /// live clock, so overtime may be entered by hand for it.
    /// </summary>
    public bool IsPastDate => AttendanceDate.Date < POS.Client.Helpers.IstDateTime.Today;
    [ObservableProperty] private string _notes = string.Empty;

    // ── List / filter / pagination ──────────────────────────────────
    [ObservableProperty] private Staff? _filterStaff;
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private DateTime? _filterStartDate = POS.Client.Helpers.IstDateTime.Today.AddDays(-7);
    [ObservableProperty] private DateTime? _filterEndDate = POS.Client.Helpers.IstDateTime.Today;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<StaffAttendance> Records { get; } = new();
    public ObservableCollection<Staff> StaffList { get; } = new();
    public ObservableCollection<Staff> StaffFilters { get; } = new();
    public IReadOnlyList<StaffEnums.Option> StatusOptions => StaffEnums.AttendanceStatusOptions;
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.StaffAttendance);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffAttendance);
    /// <summary>Monthly matrix needs attendance READ (the server still limits non-managers to their own rows).</summary>
    public bool CanViewMonth => _permissions.CanRead(AppModules.StaffAttendance);

    /// <summary>Raised with a ready matrix view model; the view opens the monthly attendance window.</summary>
    public event Action<StaffAttendanceMonthViewModel>? MonthViewRequested;

    public StaffAttendanceViewModel(IStaffService staffService, IPermissionService permissions, ITabularExportService exporter)
    {
        _staffService = staffService;
        _permissions = permissions;
        _exporter = exporter;
        _selectedStatus = StaffEnums.AttendanceStatusOptions.FirstOrDefault();

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.AttendanceStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadStaffAsync();
        await LoadRecordsAsync();
    }

    private async Task LoadStaffAsync()
    {
        try
        {
            var paged = await _staffService.GetPagedAsync(1, 200, status: "active");
            StaffList.Clear();
            StaffFilters.Clear();
            StaffFilters.Add(new Staff { Id = string.Empty, Name = "— All Staff —" });
            foreach (var s in paged.Items) { StaffList.Add(s); StaffFilters.Add(s); }
            FilterStaff ??= StaffFilters.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    [RelayCommand]
    public async Task MarkAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to mark attendance."); return; }
        if (SelectedStaff == null || string.IsNullOrEmpty(SelectedStaff.Id))
        {
            SetError("Please select a staff member.");
            return;
        }

        // Attendance is always marked for today (no date picker). Re-stamp in case the
        // screen stayed open past midnight.
        AttendanceDate = POS.Client.Helpers.IstDateTime.Today;

        if (AttendanceDate.Date > POS.Client.Helpers.IstDateTime.Today)
        {
            SetError("Attendance cannot be marked for a future date.");
            return;
        }

        var request = new MarkAttendanceRequest
        {
            StaffId = SelectedStaff.Id,
            Status = SelectedStatus?.Value ?? "present",
            Date = AttendanceDate.ToString("yyyy-MM-dd"),
            OvertimeMinutes = IsPastDate && OvertimeMinutes > 0 ? OvertimeMinutes : null,
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
        };

        SetBusy(true, "Recording attendance…");
        try
        {
            var result = await _staffService.MarkAttendanceAsync(request);
            if (result.Success)
            {
                var checkIn = result.Data?.CheckInLabel;
                SetBusy(false, !string.IsNullOrEmpty(result.Data?.CheckInAt)
                    ? $"Attendance recorded. Checked in at {checkIn}."
                    : "Attendance recorded.");
                ClearForm();
                await LoadRecordsAsync();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Failed to record attendance.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    // Only today's checked-in row without a check-out can be checked out (server rule).
    private static bool CanCheckOut(StaffAttendance? record) => record?.CanCheckOut == true;

    [RelayCommand(CanExecute = nameof(CanCheckOut))]
    public async Task CheckOutAsync(StaffAttendance? record)
    {
        if (record?.StaffRef == null || !record.StaffRef.HasValue) return;
        if (!CanUpdate) { SetError("You don't have permission to check out staff."); return; }
        if (!Services.DialogService.Confirm($"Check out {record.StaffName} now?", "Check Out")) return;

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
        MonthViewRequested?.Invoke(new StaffAttendanceMonthViewModel(_staffService, staff));
    }

    // Staff outside the active list (inactive / terminated): build what the matrix needs from the row.
    private static Staff StaffFromRecord(StaffAttendance record) => new()
    {
        Id = record.StaffRef!.Id,
        Name = record.StaffRef.Name,
        StaffCode = record.StaffRef.StaffCode,
        Role = record.StaffRef.Role,
        StoreRef = record.StoreRef,
    };

    [RelayCommand]
    public void ClearForm()
    {
        SelectedStaff = null;
        SelectedStatus = StatusOptions.FirstOrDefault();
        AttendanceDate = POS.Client.Helpers.IstDateTime.Today;
        OvertimeMinutes = 0;
        Notes = string.Empty;
        ClearError();
    }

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
            var paged = await _staffService.GetAttendanceAsync(
                CurrentPage, PageSize,
                staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
                status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
                startDate: FilterStartDate?.ToString("yyyy-MM-dd"),
                endDate: FilterEndDate?.ToString("yyyy-MM-dd"));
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
        .Integer("Overtime (mins)", a => a.OvertimeMinutes, ExportTotal.Sum)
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
        var paged = await _staffService.GetAttendanceAsync(
            page, pageSize,
            staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
            status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
            startDate: FilterStartDate?.ToString("yyyy-MM-dd"),
            endDate: FilterEndDate?.ToString("yyyy-MM-dd"));
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
