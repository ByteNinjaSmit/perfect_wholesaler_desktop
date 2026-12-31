using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Staffing;
using POS.Client.Views.Staff;

namespace POS.Client.ViewModels;

/// <summary>One filter pill above the payroll table (a staff role; empty value = everyone).</summary>
public partial class PayrollFilterPill : ObservableObject
{
    public string Value { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    [ObservableProperty] private bool _isActive;
}

/// <summary>Dashboard part of Salary &amp; Payroll: cards, filters, selection, batch pay and row shortcuts.</summary>
public partial class StaffSalaryViewModel
{
    public const string LockedFilter = "locked";
    private const string AllRoles = "";

    private readonly IStaffDialogs _dialogs;
    private string _roleFilter = AllRoles;

    // ── Dialog seams (replaceable for tests) ───────────────────────
    public Action<RunPayrollViewModel> ShowRunPayroll { get; set; } =
        viewModel => ShowOwned(new RunPayrollWindow(viewModel));

    // ── Filters ────────────────────────────────────────────────────
    public ObservableCollection<PayrollFilterPill> RolePills { get; } = new();

    public IReadOnlyList<StaffEnums.Option> BoardStatusOptions { get; } = new[]
        {
            new StaffEnums.Option { Value = string.Empty, Label = "All statuses" },
        }
        .Concat(StaffEnums.SalaryStateOptions)
        .Append(new StaffEnums.Option { Value = LockedFilter, Label = "Locked" })
        .ToList();

    [ObservableProperty] private StaffEnums.Option? _boardStatus;

    partial void OnBoardStatusChanged(StaffEnums.Option? value) => ArrangeRows();

    public bool HasActiveFilters =>
        Search.Trim().Length > 0 || _roleFilter != AllRoles || !string.IsNullOrEmpty(BoardStatus?.Value);

    // The search box belongs to the Staff screen; this resets only the tab's own filters.
    public bool ShowResetFilters =>
        Rows.Count == 0 && (_roleFilter != AllRoles || !string.IsNullOrEmpty(BoardStatus?.Value));

    [RelayCommand]
    private void SelectRole(PayrollFilterPill? pill)
    {
        if (pill == null) return;
        _roleFilter = pill.Value;
        MarkActivePill();
        ArrangeRows();
    }

    [RelayCommand]
    private void ResetFilters()
    {
        _roleFilter = AllRoles;
        MarkActivePill();
        BoardStatus = BoardStatusOptions[0];
        ArrangeRows();
    }

    private void MarkActivePill()
    {
        foreach (var pill in RolePills) pill.IsActive = pill.Value == _roleFilter;
    }

    // Pills come from the roles actually on this month's payroll.
    private void RebuildRolePills()
    {
        var roles = (Board?.Rows.Select(r => r.Staff.Role) ?? Enumerable.Empty<string>())
            .Concat(Board?.Running.Select(r => r.Staff.Role) ?? Enumerable.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct()
            .OrderBy(StaffEnums.RoleLabel)
            .ToList();
        // A failed load keeps the chosen pill for the retry.
        if (Board != null && _roleFilter != AllRoles && !roles.Contains(_roleFilter)) _roleFilter = AllRoles;

        RolePills.Clear();
        RolePills.Add(new PayrollFilterPill { Value = AllRoles, Label = "All staff" });
        foreach (var role in roles) RolePills.Add(new PayrollFilterPill { Value = role, Label = StaffEnums.RoleLabel(role) });
        MarkActivePill();
    }

    private bool MatchesSearch(SalaryBoardStaff staff)
    {
        var term = Search.Trim();
        return term.Length == 0
            || new[] { staff.Name, staff.StaffCode, StaffEnums.RoleLabel(staff.Role), staff.StoreName ?? string.Empty }
                .Any(value => value.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private bool MatchesRole(SalaryBoardStaff staff) => _roleFilter == AllRoles || staff.Role == _roleFilter;

    private bool MatchesStatus(SalaryBoardRow row) => BoardStatus?.Value switch
    {
        null or "" => true,
        LockedFilter => row.Locked,
        { } state => row.State == state,
    };

    // Applies the search box, pills, status and the user's rights to the loaded board.
    private void ArrangeRows()
    {
        // Rights go on every row: Run Payroll works on the whole month, not only on what is filtered in.
        foreach (var row in Board?.Rows ?? Enumerable.Empty<SalaryBoardRow>())
        {
            row.PropertyChanged -= OnRowChanged;
            row.ApplyRights(CanCreate, CanUpdate);
            row.PropertyChanged += OnRowChanged;
        }

        Rows.Clear();
        foreach (var row in Board?.Rows ?? Enumerable.Empty<SalaryBoardRow>())
        {
            if (MatchesSearch(row.Staff) && MatchesRole(row.Staff) && MatchesStatus(row)) Rows.Add(row);
            else row.IsSelected = false; // a hidden row must never be paid by "Pay selected"
        }

        Running.Clear();
        foreach (var row in Board?.Running.Where(r => MatchesSearch(r.Staff) && MatchesRole(r.Staff))
                     ?? Enumerable.Empty<SalaryRunningRow>())
            Running.Add(row);

        var filtered = HasActiveFilters;
        DueEmptyText = Rows.Count > 0 || Board == null ? string.Empty
            : filtered ? "No staff match these filters."
            : IsCurrentMonth ? $"No salary cycle is due in {MonthTitle} yet. See Running cycles."
            : $"No salary was due in {MonthTitle}.";
        RunningEmptyText = Running.Count > 0 || Board == null ? string.Empty
            : filtered ? "No match."
            : "No cycle is running.";

        NotifySelection();
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(ShowResetFilters));
        OnPropertyChanged(nameof(ShowingText));
        OnPropertyChanged(nameof(FilteredNetText));
    }

    partial void OnBoardChanged(SalaryBoard? value)
    {
        RebuildRolePills();
        foreach (var name in CardProperties) OnPropertyChanged(name);
    }

    // ── Header and metric cards ────────────────────────────────────
    private static readonly string[] CardProperties =
    {
        nameof(TotalPayrollText), nameof(TotalPayrollCaption), nameof(ActiveStaffText), nameof(ActiveStaffCaption),
        nameof(PendingText), nameof(PendingCaption), nameof(LockedBadge), nameof(NextPayoutText), nameof(NextPayoutCaption),
    };

    private static string Inr(decimal amount) => ExportFormatting.FormatInr(amount);

    public string PayrollHeading => $"{SelectedMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} Payroll";

    public string TotalPayrollText => Inr(Stats.TotalPayable);

    public string TotalPayrollCaption => $"{Inr(Stats.Paid)} paid • {Inr(Stats.Remaining)} remaining"
        + (Stats.HasEstimate ? $"\nincludes {Inr(Stats.EstimatedNotGenerated)} estimated" : string.Empty);

    public string ActiveStaffText => (Board?.Rows.Select(r => r.Staff) ?? Enumerable.Empty<SalaryBoardStaff>())
        .Concat(Board?.Running.Select(r => r.Staff) ?? Enumerable.Empty<SalaryBoardStaff>())
        .Where(s => !s.IsLeft)
        .Select(s => s.Id)
        .Distinct()
        .Count()
        .ToString(CultureInfo.InvariantCulture);

    public string ActiveStaffCaption => $"{Stats.StaffCount} with a salary due this month";

    public string PendingText => $"{Stats.Counts.Pending + Stats.Counts.Partial + Stats.Counts.NotGenerated} Pending";

    public string PendingCaption =>
        $"{Stats.Counts.Pending} to pay • {Stats.Counts.Partial} partial • {Stats.Counts.NotGenerated} not generated"
        + $"\n{Stats.Counts.Paid} paid • {Stats.Counts.NothingDue} nothing to pay";

    /// <summary>A locked salary is the payroll's "hold": it cannot be paid until unlocked.</summary>
    public string LockedBadge
    {
        get
        {
            var locked = Board?.Rows.Count(r => r.Locked && r.State != StaffEnums.StatePaid) ?? 0;
            return locked > 0 ? $"{locked} locked" : string.Empty;
        }
    }

    // Earliest unpaid due date; when everything is paid, the next running cycle to fall due.
    private (string? Date, bool Unpaid) NextPayout()
    {
        var unpaid = Board?.Rows
            .Where(r => r.State is StaffEnums.StatePending or StaffEnums.StatePartial or StaffEnums.StateNotGenerated)
            .Select(r => r.DueDate).Where(d => d != null).Min(StringComparer.Ordinal);
        if (unpaid != null) return (unpaid, true);
        return (Board?.Running.Select(r => r.DueDate).Where(d => d != null).Min(StringComparer.Ordinal), false);
    }

    public string NextPayoutText => NextPayout().Date is { } date ? StaffDates.Long(date) : "—";

    public string NextPayoutCaption => NextPayout() switch
    {
        (null, _) => "Nothing scheduled",
        (_, true) => "Oldest unpaid salary due date",
        _ => "Next running cycle falls due",
    };

    // ── Footer ─────────────────────────────────────────────────────
    public string ShowingText
    {
        get
        {
            var staff = Rows.Select(r => r.Staff.Id).Distinct().Count();
            return Rows.Count > staff ? $"Showing {staff} staff ({Rows.Count} cycles)" : $"Showing {staff} staff";
        }
    }

    public string FilteredNetText => Inr(Rows.Sum(r => r.Amount));

    // ── Selection ──────────────────────────────────────────────────
    private bool _bulkSelecting;

    public int SelectedCount => Rows.Count(r => r.IsSelected);
    public bool HasSelection => SelectedCount > 0;
    public string SelectionText => $"{SelectedCount} selected  •  {Inr(Rows.Where(r => r.IsSelected).Sum(r => r.AmountDue))}";
    public bool CanSelectAny => Rows.Any(r => r.IsSelectable);

    /// <summary>Header checkbox: all payable rows, none, or (null) some.</summary>
    public bool? AllSelected
    {
        get
        {
            var selected = SelectedCount;
            if (selected == 0) return false;
            return selected == Rows.Count(r => r.IsSelectable) ? true : null;
        }
        set => SelectRows(value == true);
    }

    private void SelectRows(bool selected)
    {
        _bulkSelecting = true;
        foreach (var row in Rows) row.IsSelected = selected;
        _bulkSelecting = false;
        NotifySelection();
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SalaryBoardRow.IsSelected) && !_bulkSelecting) NotifySelection();
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(AllSelected));
        OnPropertyChanged(nameof(CanSelectAny));
    }

    [RelayCommand]
    private void ClearSelection() => SelectRows(false);

    // ── Batch pay ──────────────────────────────────────────────────
    /// <summary>The store the screen is filtered to, in words (confirmations and report headers).</summary>
    private async Task<string> ScopeNameAsync()
    {
        if (_authService.CurrentUser is { StoreId.Length: > 0 } own) return own.StoreName ?? "My store";
        if (StoreFilter == null) return "All stores";
        if (StoreFilter == StaffHub.CentralOnly) return "Central (no store)";
        try
        {
            return (await _storeService.GetAllAsync()).FirstOrDefault(s => s.Id == StoreFilter)?.Name ?? "Selected store";
        }
        catch { return "Selected store"; }
    }

    [RelayCommand]
    private Task RunPayrollAsync() =>
        OpenBatchAsync(Board?.Rows.ToList() ?? new List<SalaryBoardRow>(), "Run Payroll");

    [RelayCommand]
    private Task PaySelectedAsync()
    {
        var rows = Rows.Where(r => r.IsSelected).ToList();
        return rows.Count == 0 ? Task.CompletedTask : OpenBatchAsync(rows, "Pay Selected");
    }

    private Task OpenBatchAsync(IReadOnlyList<SalaryBoardRow> rows, string title) => RunExclusiveAsync(async () =>
    {
        // While a month is loading the rows on screen still belong to the previous one.
        if (!CanUpdate || Board == null || IsBoardLoading) return;
        var viewModel = new RunPayrollViewModel(_staffService, _cashBank, rows, title,
            $"{MonthTitle}  ·  {await ScopeNameAsync()}");
        ShowRunPayroll(viewModel);
        if (!viewModel.Attempted) return;
        SetBusy(false, viewModel.SummaryText);
        await SavedAsync();
    });

    // ── Staff shortcuts ────────────────────────────────────────────
    public bool CanEditStaff => _permissions.CanUpdate(AppModules.Staff);
    public bool CanViewAttendance => _permissions.CanRead(AppModules.StaffAttendance);

    [RelayCommand]
    private Task EditStaffAsync(SalaryBoardRow? row) => RunExclusiveAsync(async () =>
    {
        if (row == null || !CanEditStaff) return;
        try
        {
            // The board carries only a few fields: the window needs the whole record.
            var found = await _staffService.GetPagedAsync(1, StaffPickerSize, search: row.Staff.StaffCode);
            var staff = found.Items.FirstOrDefault(s => s.Id == row.Staff.Id);
            if (staff == null) { SetError("That staff member could not be found."); return; }
            if (_dialogs.StaffForm(staff)) await SavedAsync();
        }
        catch (Exception ex) { SetError(ex.Message); }
    });

    /// <summary>Days worked come from attendance: this opens the staff member's month, where it is corrected.</summary>
    [RelayCommand]
    private async Task OpenAttendanceAsync(SalaryBoardRow? row)
    {
        if (row == null || !CanViewAttendance) return;
        var staff = new Staff
        {
            Id = row.Staff.Id,
            Name = row.Staff.Name,
            StaffCode = row.Staff.StaffCode,
            Role = row.Staff.Role,
            Status = row.Staff.Status,
            StoreRef = new PopulatedRef { Id = row.Staff.StoreId ?? string.Empty, Name = row.Staff.StoreName ?? string.Empty },
        };
        var viewModel = new StaffAttendanceMonthViewModel(_staffService, staff,
            canCorrect: _permissions.CanCreate(AppModules.StaffAttendance));
        if (AttendanceDayCodes.ParseDayKey(row.PeriodEnd) is { } end) viewModel.SelectedMonth = AttendanceDayCodes.MonthStart(end);
        ShowOwned(new StaffAttendanceMonthWindow(viewModel));
        if (viewModel.Changed) await SavedAsync();
    }

    // ── Bonus ──────────────────────────────────────────────────────
    public bool CanGiveBonus => _permissions.CanCreate(AppModules.StaffIncentive);

    /// <summary>A bonus paid on its own: the salary and its amounts stay as they are.</summary>
    [RelayCommand]
    private Task GiveBonusAsync(SalaryBoardRow? row) => RunExclusiveAsync(async () =>
    {
        if (row == null || !CanGiveBonus) return;
        if (row.Staff.IsLeft)
        {
            SetError($"{row.Staff.Name} has left, so a bonus cannot be given.");
            return;
        }
        var staff = new Staff
        {
            Id = row.Staff.Id,
            Name = row.Staff.Name,
            StaffCode = row.Staff.StaffCode,
            StoreRef = new PopulatedRef { Id = row.Staff.StoreId ?? string.Empty, Name = row.Staff.StoreName ?? string.Empty },
        };
        if (!await _dialogs.GiveBonusAsync(staff)) return;
        SetBusy(false, $"Bonus recorded for {row.Staff.Name}.");
        Changed?.Invoke();
    });

    // ── Payslip ────────────────────────────────────────────────────
    /// <summary>A generated salary shows its slip; a cycle not generated yet shows the estimate.</summary>
    [RelayCommand]
    private Task ShowPayslipAsync(SalaryBoardRow? row) => row switch
    {
        null => Task.CompletedTask,
        { ShowPrint: true } => OpenPayslipAsync(row.SalaryId!, null, row.Staff),
        _ => PreviewRowAsync(row),
    };

    private Task OpenPayslipAsync(string salaryId, StaffSalary? fallback, SalaryBoardStaff? staff) =>
        RunExclusiveAsync(async () =>
        {
            if (await LoadSlipAsync(salaryId, fallback) is not { } slip) return;
            SalarySlipLauncher.Open(slip.Salary, slip.Business, staff);
        });
}
