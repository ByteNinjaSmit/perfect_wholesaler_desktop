using System.Collections.ObjectModel;
using System.Windows;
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
using POS.Client.ViewModels.Staffing;
using POS.Client.Views.Common;
using POS.Client.Views.Staff;

namespace POS.Client.ViewModels;

/// <summary>
/// Salary tab: a month board of 30-day salary cycles (who is paid, who remains) with the per-row
/// actions, the cycles still running, the history of generated salaries and the incentives.
/// Store and search come from the Staff screen.
/// </summary>
public partial class StaffSalaryViewModel : BaseViewModel, IExportableList, IStaffHubTab
{
    private readonly IStaffService _staffService;
    private readonly IStoreService _storeService;
    private readonly IBusinessService _businessService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;
    private readonly IAuthService _authService;
    private readonly ICashBankService _cashBank;
    private readonly Func<DateTime> _today = () => IstDateTime.Today;

    private const int PageSize = 30;
    private const int StaffPickerSize = 200;
    private const int PastMonthsInPicker = 12;
    private const int CancelReasonMinLength = 3;
    private const int CancelReasonMaxLength = 500;
    private const int BatchErrorsShown = 12;

    public const int DueTab = 0;
    public const int RunningTab = 1;
    public const int HistoryTab = 2;
    public const int IncentivesTab = 3;
    private const int HistoryFetchSize = 200;

    // Cached firm profile for the salary-slip header (loaded once).
    private Models.Business? _business;
    private bool _loaded;
    private int _boardVersion;
    private string? _storeId;

    // ── Board ───────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle), nameof(PayrollHeading), nameof(DueTabTitle), nameof(IsCurrentMonth))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime _selectedMonth;

    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private bool _isBoardLoading;
    [ObservableProperty] private string _boardError = string.Empty;
    [ObservableProperty] private string _dueEmptyText = string.Empty;
    [ObservableProperty] private string _runningEmptyText = string.Empty;
    [ObservableProperty] private int _selectedTabIndex = DueTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Stats), nameof(HasOlderOutstanding), nameof(OlderOutstandingText),
        nameof(GenerateAllText), nameof(CanGenerateAll))]
    private SalaryBoard? _board;

    public ObservableCollection<AttendanceMonthOption> MonthOptions { get; } = new();
    public ObservableCollection<SalaryBoardRow> Rows { get; } = new();
    public ObservableCollection<SalaryRunningRow> Running { get; } = new();

    public SalaryBoardStats Stats => Board?.Stats ?? new SalaryBoardStats();
    public string MonthTitle => StaffDates.Month(SelectedMonth);
    public string DueTabTitle => $"Due in {MonthTitle}";
    public bool IsCurrentMonth => SelectedMonth == CurrentMonth;
    private DateTime CurrentMonth => AttendanceDayCodes.MonthStart(_today());

    public bool HasOlderOutstanding => Board?.OlderOutstanding is { Count: > 0 };
    public string OlderOutstandingText
    {
        get
        {
            if (Board?.OlderOutstanding is not { Count: > 0 } older) return string.Empty;
            var text = $"{older.Count} earlier cycle(s) still outstanding (₹{older.Amount:N2})";
            if (StaffDates.ParseMonthKey(older.OldestMonth) is { } oldest) text += $" — oldest {StaffDates.Month(oldest)}";
            return text;
        }
    }

    public string GenerateAllText => $"Generate all due ({Stats.Counts.NotGenerated})";
    public bool CanGenerateAll => CanCreate && Stats.Counts.NotGenerated > 0;

    // ── History list / filter / pagination ──────────────────────────
    [ObservableProperty] private Staff? _filterStaff;
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<StaffSalary> Salaries { get; } = new();
    public ObservableCollection<Staff> StaffFilters { get; } = new();
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.StaffSalary);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffSalary);

    public bool ViewPayroll => _permissions.CanRead(AppModules.StaffSalary);
    public StaffIncentivesViewModel Incentives { get; }

    public event Action? Changed;

    public StaffSalaryViewModel(IStaffService staffService, IStoreService storeService,
        IBusinessService businessService, IPermissionService permissions, ITabularExportService exporter,
        IAuthService authService, ICashBankService cashBank, IStaffDialogs dialogs, StaffIncentivesViewModel incentives)
    {
        _dialogs = dialogs;
        Incentives = incentives;
        Incentives.Changed += () => Changed?.Invoke();
        _boardStatus = BoardStatusOptions[0];
        _staffService = staffService;
        _storeService = storeService;
        _businessService = businessService;
        _permissions = permissions;
        _exporter = exporter;
        _authService = authService;
        _cashBank = cashBank;

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.SalaryStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();

        for (var i = 0; i <= PastMonthsInPicker; i++)
            MonthOptions.Add(new AttendanceMonthOption { Month = CurrentMonth.AddMonths(-i) });
        _selectedMonth = CurrentMonth;
        if (!ViewPayroll) _selectedTabIndex = IncentivesTab;
    }

    public async Task ShowAsync(StaffHubFilter filter)
    {
        var storeChanged = !_loaded || filter.StoreId != _storeId;
        var searchChanged = filter.Search != Search;
        _storeId = filter.StoreId;
        Search = filter.Search;
        await Incentives.ShowAsync(filter);
        if (!ViewPayroll) return;

        if (!storeChanged)
        {
            if (searchChanged && SelectedTabIndex == HistoryTab) await ReloadHistoryAsync();
            return;
        }
        _loaded = true;
        // History may be the open tab already.
        if (SelectedTabIndex == HistoryTab) await OpenHistoryAsync();
        await LoadBoardAsync();
    }

    /// <summary>Opens the payroll on a month (the pending final salary of someone who rejoins).</summary>
    public void ShowMonth(DateTime month)
    {
        SelectedTabIndex = DueTab;
        GoToMonth(month);
    }

    // "" never reaches here: null => all stores (omit); "null" => central only; else a store id.
    private string? StoreFilter => _storeId;

    partial void OnSelectedMonthChanged(DateTime value)
    {
        var month = AttendanceDayCodes.MonthStart(value);
        if (month != value) { SelectedMonth = month; return; }
        if (month > CurrentMonth) { SelectedMonth = CurrentMonth; return; }
        if (!IsCurrentMonth && SelectedTabIndex == RunningTab) SelectedTabIndex = DueTab;
        if (_loaded) _ = LoadBoardAsync();
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (_loaded && value == HistoryTab) _ = OpenHistoryAsync();
    }

    partial void OnSearchChanged(string value) => ArrangeRows();
    private void GoToMonth(DateTime month)
    {
        month = AttendanceDayCodes.MonthStart(month);
        if (month <= CurrentMonth && MonthOptions.All(o => o.Month != month))
        {
            var index = 0;
            while (index < MonthOptions.Count && MonthOptions[index].Month > month) index++;
            MonthOptions.Insert(index, new AttendanceMonthOption { Month = month });
        }
        SelectedMonth = month;
    }

    [RelayCommand]
    private void PrevMonth() => GoToMonth(SelectedMonth.AddMonths(-1));

    private bool CanGoNext() => SelectedMonth < CurrentMonth;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextMonth() => GoToMonth(SelectedMonth.AddMonths(1));

    [RelayCommand]
    private void GoToOlder()
    {
        if (StaffDates.ParseMonthKey(Board?.OlderOutstanding?.OldestMonth) is { } oldest)
        {
            SelectedTabIndex = DueTab;
            GoToMonth(oldest);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task RefreshAsync()
    {
        await Incentives.RefreshAsync();
        if (!ViewPayroll) return;
        await LoadBoardAsync();
        if (SelectedTabIndex == HistoryTab) await LoadHistoryAsync();
    }

    // After a save: the board again, and the other tabs are told.
    private async Task SavedAsync()
    {
        await LoadBoardAsync();
        Changed?.Invoke();
    }

    public async Task LoadBoardAsync()
    {
        var version = ++_boardVersion;
        IsBoardLoading = true;
        try
        {
            var result = await _staffService.GetSalaryBoardAsync(StaffDates.MonthKey(SelectedMonth), StoreFilter);
            if (version != _boardVersion) return;
            if (result.Success && result.Data != null)
            {
                BoardError = string.Empty;
                Board = result.Data;
            }
            else
            {
                Board = null;
                BoardError = result.Message.Length > 0 ? result.Message : "Could not load the payroll for this month.";
            }
            ArrangeRows();
        }
        catch (Exception ex)
        {
            if (version != _boardVersion) return;
            Board = null;
            BoardError = $"Could not load the payroll: {ex.Message}";
            ArrangeRows();
        }
        finally { if (version == _boardVersion) IsBoardLoading = false; }
    }

    // ── Row actions ─────────────────────────────────────────────────
    private static string Title(SalaryBoardStaff staff) =>
        string.IsNullOrWhiteSpace(staff.StaffCode) ? staff.Name : $"{staff.Name} ({staff.StaffCode})";

    private static bool? ShowOwned(Window window)
    {
        window.Owner = Application.Current.MainWindow;
        return window.ShowDialog();
    }

    private async Task OpenPreviewAsync(SalaryPreviewViewModel viewModel, string done)
    {
        if (ShowOwned(new SalaryPreviewWindow(viewModel)) != true) return;
        SetBusy(false, done);
        await SavedAsync();
    }

    [RelayCommand]
    private Task PreviewRowAsync(SalaryBoardRow? row) => row == null
        ? Task.CompletedTask
        : OpenPreviewAsync(new SalaryPreviewViewModel(_staffService, SalaryPreviewMode.View, row.Staff.Id,
            Title(row.Staff), row.PeriodStart, row.SalaryId), string.Empty);

    [RelayCommand]
    private Task PreviewRunningAsync(SalaryRunningRow? row) => row == null
        ? Task.CompletedTask
        : OpenPreviewAsync(new SalaryPreviewViewModel(_staffService, SalaryPreviewMode.View, row.Staff.Id,
            Title(row.Staff), row.PeriodStart, salaryId: null), string.Empty);

    [RelayCommand]
    private Task GenerateRowAsync(SalaryBoardRow? row) => row is not { ShowGenerate: true }
        ? Task.CompletedTask
        : OpenPreviewAsync(new SalaryPreviewViewModel(_staffService, SalaryPreviewMode.Generate, row.Staff.Id,
            Title(row.Staff), row.PeriodStart, salaryId: null), "Salary generated.");

    [RelayCommand]
    private Task RegenerateRowAsync(SalaryBoardRow? row) => row is not { ShowRegenerate: true }
        ? Task.CompletedTask
        : OpenPreviewAsync(new SalaryPreviewViewModel(_staffService, SalaryPreviewMode.Regenerate, row.Staff.Id,
            Title(row.Staff), row.PeriodStart, row.SalaryId), "Salary regenerated.");

    [RelayCommand]
    private async Task PayRowAsync(SalaryBoardRow? row)
    {
        if (row is not { ShowPay: true }) return;
        var viewModel = new PaySalaryViewModel(_staffService, _cashBank, row);
        if (ShowOwned(new PaySalaryWindow(viewModel)) != true) return;
        SetBusy(false, "Salary payment recorded.");
        await SavedAsync();
    }

    [RelayCommand]
    private void ShowPayments(SalaryBoardRow? row)
    {
        if (row is { ShowPayments: true }) ShowOwned(new SalaryPaymentsWindow(_staffService, row));
    }

    [RelayCommand]
    private Task CancelRowAsync(SalaryBoardRow? row) => RunExclusiveAsync(async () =>
    {
        if (row is not { ShowCancel: true }) return;

        var dialog = new TextInputDialog("Cancel Salary", $"Reason for cancelling {row.Staff.Name}'s salary ({row.PeriodLabel}):")
        {
            Owner = Application.Current.MainWindow,
        };
        if (dialog.ShowDialog() != true) return;
        if (dialog.Value.Length is < CancelReasonMinLength or > CancelReasonMaxLength)
        {
            DialogService.Warning($"The reason must be {CancelReasonMinLength} to {CancelReasonMaxLength} characters.", "Cancel Salary");
            return;
        }
        if (!DialogService.Confirm(
                $"Cancel the salary of {row.Staff.Name} for {row.PeriodLabel} (₹{row.Amount:N2})?\n" +
                "It can be generated again afterwards.", "Cancel Salary"))
            return;

        await PostAsync(() => _staffService.CancelSalaryAsync(row.SalaryId!, dialog.Value),
            "Cancelling salary…", "Salary cancelled.", "Cancel failed.");
    });

    [RelayCommand]
    private Task ToggleLockAsync(SalaryBoardRow? row) => RunExclusiveAsync(async () =>
    {
        if (row == null || !(row.ShowLock || row.ShowUnlock)) return;
        var lockIt = !row.Locked;
        await PostAsync(() => _staffService.SetSalaryLockAsync(row.SalaryId!, lockIt),
            lockIt ? "Locking…" : "Unlocking…", lockIt ? "Locked." : "Unlocked.", "Lock change failed.");
    });

    private async Task PostAsync(Func<Task<ApiResponse<StaffSalary>>> call, string busy, string done, string failure)
    {
        SetBusy(true, busy);
        try
        {
            var result = await call();
            if (result.Success) SetBusy(false, done);
            else SetError(result.Message.Length > 0 ? result.Message : failure);
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
        await SavedAsync();
    }

    [RelayCommand]
    private Task PrintRowSlipAsync(SalaryBoardRow? row) =>
        row is { ShowPrint: true } ? PrintSlipByIdAsync(row.SalaryId!, null) : Task.CompletedTask;

    [RelayCommand]
    private Task PrintSlipAsync(StaffSalary? salary) =>
        salary == null ? Task.CompletedTask : OpenPayslipAsync(salary.Id, salary, staff: null);

    // Re-fetch for the fully-populated staff (bank/PAN/UPI) the list omits.
    private async Task<(StaffSalary Salary, Models.Business? Business)?> LoadSlipAsync(string salaryId, StaffSalary? fallback)
    {
        SetBusy(true, "Preparing slip…");
        try
        {
            var full = await _staffService.GetSalaryByIdAsync(salaryId) ?? fallback;
            if (full == null) { SetError("Salary record not found."); return null; }
            _business ??= await _businessService.GetAsync();
            SetBusy(false, string.Empty);
            return (full, _business);
        }
        catch (Exception ex) { SetError(ex.Message); return null; }
    }

    private async Task PrintSlipByIdAsync(string salaryId, StaffSalary? fallback)
    {
        if (await LoadSlipAsync(salaryId, fallback) is not { } slip) return;
        ShowOwned(new SalarySlipPrintWindow(Models.SalarySlipPrintData.From(slip.Salary, slip.Business)));
    }

    [RelayCommand]
    private Task GenerateAllAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanGenerateAll) return;
        var scope = await ScopeNameAsync();
        var message = $"Generate salary for {Stats.Counts.NotGenerated} due cycle(s) in {MonthTitle} ({scope})?\n" +
                      "Advances will be auto-deducted.";
        if (HasOlderOutstanding) message += "\nEarlier cycles not generated yet are included.";
        if (!DialogService.Confirm(message, "Generate All Due")) return;

        var request = new GeneratePayrollBatchRequest
        {
            Month = StaffDates.MonthKey(SelectedMonth),
            StoreId = StoreFilter,
            AutoDeductAdvances = true,
        };

        SetBusy(true, "Generating salaries…");
        try
        {
            var result = await _staffService.GeneratePayrollBatchAsync(request);
            if (result.Success && result.Data != null)
            {
                SetBusy(false, $"Payroll: {result.Data.Created} generated, {result.Data.Skipped} skipped, {result.Data.Failed} failed.");
                DialogService.Info(Summarise(result.Data), "Generate All Due");
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Generation failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
        await SavedAsync();
    });

    private static string Summarise(PayrollBatchResult r)
    {
        var lines = new List<string>
        {
            $"Staff checked: {r.Total}",
            $"Generated: {r.Created}",
            $"Skipped (already done): {r.Skipped}",
            $"Failed: {r.Failed}",
        };
        if (r.Errors.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(r.Errors.Take(BatchErrorsShown)
                .Select(e => $"• {e.Name} ({StaffDates.Short(e.PeriodStart)}): {e.Message}"));
            if (r.Errors.Count > BatchErrorsShown) lines.Add($"…and {r.Errors.Count - BatchErrorsShown} more.");
        }
        return string.Join(Environment.NewLine, lines);
    }

    // ── History tab ─────────────────────────────────────────────────
    private async Task OpenHistoryAsync()
    {
        try
        {
            // Every staff member, including those who left: their salaries stay in history.
            var keep = FilterStaff?.Id;
            var paged = await _staffService.GetPagedAsync(1, StaffPickerSize);
            StaffFilters.Clear();
            StaffFilters.Add(new Staff { Id = string.Empty, Name = "— All Staff —" });
            foreach (var s in paged.Items) StaffFilters.Add(s);
            FilterStaff = StaffFilters.FirstOrDefault(s => s.Id == keep) ?? StaffFilters.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }
        await LoadHistoryAsync();
    }

    [RelayCommand] public async Task SearchHistoryAsync() { CurrentPage = 1; await LoadHistoryAsync(); }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadHistoryAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadHistoryAsync();
    }

    private Task ReloadHistoryAsync()
    {
        CurrentPage = 1;
        return LoadHistoryAsync();
    }

    private bool MatchesSearch(StaffSalary salary) =>
        salary.StaffName.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);

    // The server has no name search here, so a search reads every record and pages nothing.
    private async Task<PagedResponse<StaffSalary>> SearchSalariesAsync()
    {
        var all = new List<StaffSalary>();
        for (var page = 1; ; page++)
        {
            var paged = await FetchHistoryAsync(page, HistoryFetchSize);
            all.AddRange(paged.Items);
            if (paged.Items.Count == 0 || page >= paged.TotalPages) break;
        }
        var matches = all.Where(MatchesSearch).ToList();
        return new PagedResponse<StaffSalary>
        {
            Items = matches, TotalCount = matches.Count, Page = 1, PageSize = Math.Max(1, matches.Count),
        };
    }

    private Task<PagedResponse<StaffSalary>> FetchHistoryAsync(int page, int pageSize) =>
        _staffService.GetSalariesAsync(
            page, pageSize,
            staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
            status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value,
            storeId: StoreFilter);

    private async Task LoadHistoryAsync()
    {
        SetBusy(true, "Loading salaries…");
        try
        {
            var paged = Search.Trim().Length > 0
                ? await SearchSalariesAsync()
                : await FetchHistoryAsync(CurrentPage, PageSize);
            Salaries.Clear();
            foreach (var s in paged.Items) Salaries.Add(s);
            TotalCount = paged.TotalCount;
            TotalPages = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF): the month board, or the history list on that tab ──
    private static readonly IReadOnlyList<ExportColumn> BoardColumns = ExportColumnBuilder.For<SalaryBoardRow>()
        .Text("Staff", r => r.Staff.Name)
        .Text("Code", r => r.Staff.StaffCode)
        .Text("Store", r => r.Staff.StoreName ?? string.Empty)
        .Text("Period", r => r.PeriodLabel)
        .Text("Due Date", r => StaffDates.Long(r.DueDate))
        .Integer("Present", r => r.PresentDays, ExportTotal.Sum)
        .Integer("Payable Days", r => r.PayableDays, ExportTotal.Sum)
        .Currency("Rate/Day", r => r.PerDayRate)
        .Currency("Earned", r => r.Earned ?? 0, ExportTotal.Sum)
        .Currency("Bonus / Allowance", r => r.Additions ?? 0, ExportTotal.Sum)
        .Currency("Deductions", r => r.Deductions ?? 0, ExportTotal.Sum)
        .Currency("Net / Est.", r => r.Amount, ExportTotal.Sum)
        .Currency("Paid", r => r.AmountPaid, ExportTotal.Sum)
        .Currency("Due", r => r.AmountDue, ExportTotal.Sum)
        .Text("Status", r => r.StateLabel)
        .Text("Left", r => r.Staff.IsLeft ? StaffDates.Long(r.Staff.ExitDate) : string.Empty)
        .Build();

    private static readonly IReadOnlyList<ExportColumn> HistoryColumns = ExportColumnBuilder.For<StaffSalary>()
        .Text("Staff", s => s.StaffName)
        .Text("Period", s => s.PeriodLabel)
        .Currency("Basic", s => s.Basic, ExportTotal.Sum)
        .Currency("Bonus", s => s.Bonus, ExportTotal.Sum)
        .Currency("Overtime", s => s.Overtime, ExportTotal.Sum)
        .Currency("Incentive", s => s.Incentive, ExportTotal.Sum)
        .Currency("Deductions", s => s.TotalDeductions, ExportTotal.Sum)
        .Currency("Net Salary", s => s.NetPayable, ExportTotal.Sum)
        .Currency("Amount Paid", s => s.AmountPaid, ExportTotal.Sum)
        .Text("Status", s => s.StatusLabel)
        .Text("Mode", s => s.PaymentMode)
        .Build();

    private string _exportStore = string.Empty;
    private bool _exportHistory;
    private List<SalaryBoardRow> _exportRows = new();

    public bool CanExport => _permissions.CanExport(AppModules.StaffSalary);

    public string ExportTitle => _exportHistory ? "Salary History" : $"Staff Salaries - {MonthTitle}";

    public IReadOnlyList<ExportColumn> ExportColumns => _exportHistory ? HistoryColumns : BoardColumns;

    public void BeginExport()
    {
        _exportHistory = SelectedTabIndex == HistoryTab;
        _exportRows = Rows.ToList();
    }

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!_exportHistory) list.Add(("Month", MonthTitle));
        if (StoreFilter != null) list.Add(("Store", _exportStore));
        if (_exportHistory)
        {
            if (!string.IsNullOrEmpty(FilterStaff?.Id)) list.Add(("Staff", FilterStaff.Name));
            if (!string.IsNullOrEmpty(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
            if (!string.IsNullOrWhiteSpace(Search)) list.Add(("Search", Search.Trim()));
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(Search)) list.Add(("Search", Search.Trim()));
            if (_roleFilter.Length > 0) list.Add(("Role", StaffEnums.RoleLabel(_roleFilter)));
            if (!string.IsNullOrEmpty(BoardStatus?.Value)) list.Add(("Status", BoardStatus.Label));
        }
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        if (_exportHistory && Search.Trim().Length > 0)
        {
            var matches = (await SearchSalariesAsync()).Items;
            return new ExportPage(matches.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList(), matches.Count);
        }
        if (_exportHistory)
        {
            var paged = await FetchHistoryAsync(page, pageSize);
            return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
        }
        var rows = _exportRows.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList();
        return new ExportPage(rows, _exportRows.Count);
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        _exportStore = await ScopeNameAsync();
        await _exporter.ExportAsync(this, ExportFileType.Excel);
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        _exportStore = await ScopeNameAsync();
        await _exporter.ExportAsync(this, ExportFileType.Pdf);
    }
}
