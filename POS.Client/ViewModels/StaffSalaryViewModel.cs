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
using POS.Client.Views.Common;
using POS.Client.Views.Staff;

namespace POS.Client.ViewModels;

/// <summary>
/// Salary &amp; Payroll: a month board of 30-day salary cycles (who is paid, who remains) with the
/// per-row actions, the cycles still running, and the history of generated salaries.
/// </summary>
public partial class StaffSalaryViewModel : BaseViewModel, IExportableList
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

    // Month another screen asked this one to open on (consumed by the next Init).
    private static DateTime? _requestedMonth;

    /// <summary>Makes the next Salary &amp; Payroll screen open on <paramref name="month"/>.</summary>
    public static void RequestMonth(DateTime month) => _requestedMonth = AttendanceDayCodes.MonthStart(month);

    // Cached firm profile for the salary-slip header (loaded once).
    private Models.Business? _business;
    private bool _initialized;
    private int _boardVersion;

    // ── Board ───────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle), nameof(DueTabTitle), nameof(IsCurrentMonth))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime _selectedMonth;

    [ObservableProperty] private Store? _selectedStore;
    [ObservableProperty] private bool _showStorePicker;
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
    public ObservableCollection<Store> Stores { get; } = new();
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

    public string GenerateAllText => $"⚙  Generate all due ({Stats.Counts.NotGenerated})";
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

    public StaffSalaryViewModel(IStaffService staffService, IStoreService storeService,
        IBusinessService businessService, IPermissionService permissions, ITabularExportService exporter,
        IAuthService authService, ICashBankService cashBank)
    {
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
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (!_initialized)
        {
            await LoadStoresAsync();
            if (_requestedMonth is { } month)
            {
                _requestedMonth = null;
                GoToMonth(month);
            }
            _initialized = true;
        }
        // History may have been opened while the stores were still loading.
        if (SelectedTabIndex == HistoryTab) await OpenHistoryAsync();
        await LoadBoardAsync();
    }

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

    // "" => all stores (omit); "null" => central only; else a store id.
    private string? StoreFilter => string.IsNullOrEmpty(SelectedStore?.Id) ? null : SelectedStore!.Id;

    partial void OnSelectedMonthChanged(DateTime value)
    {
        var month = AttendanceDayCodes.MonthStart(value);
        if (month != value) { SelectedMonth = month; return; }
        if (month > CurrentMonth) { SelectedMonth = CurrentMonth; return; }
        if (!IsCurrentMonth && SelectedTabIndex == RunningTab) SelectedTabIndex = DueTab;
        if (_initialized) _ = LoadBoardAsync();
    }

    partial void OnSelectedStoreChanged(Store? value)
    {
        if (!_initialized) return;
        _ = LoadBoardAsync();
        if (SelectedTabIndex == HistoryTab) { CurrentPage = 1; _ = LoadHistoryAsync(); }
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (_initialized && value == HistoryTab) _ = OpenHistoryAsync();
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
    private async Task RefreshAsync()
    {
        await LoadBoardAsync();
        if (SelectedTabIndex == HistoryTab) await LoadHistoryAsync();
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

    // Applies the search box and the user's rights to the loaded board.
    private void ArrangeRows()
    {
        var term = Search.Trim();
        bool Matches(SalaryBoardStaff s) => term.Length == 0
            || s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || s.StaffCode.Contains(term, StringComparison.OrdinalIgnoreCase);

        Rows.Clear();
        foreach (var row in Board?.Rows.Where(r => Matches(r.Staff)) ?? Enumerable.Empty<SalaryBoardRow>())
            Rows.Add(row.ApplyRights(CanCreate, CanUpdate));

        Running.Clear();
        foreach (var row in Board?.Running.Where(r => Matches(r.Staff)) ?? Enumerable.Empty<SalaryRunningRow>())
            Running.Add(row);

        DueEmptyText = Rows.Count > 0 || Board == null ? string.Empty
            : term.Length > 0 ? "No match."
            : IsCurrentMonth ? $"No salary cycle is due in {MonthTitle} yet. See Running cycles."
            : $"No salary was due in {MonthTitle}.";
        RunningEmptyText = Running.Count > 0 || Board == null ? string.Empty
            : term.Length > 0 ? "No match."
            : "No cycle is running.";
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
        await LoadBoardAsync();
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
        await LoadBoardAsync();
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
        await LoadBoardAsync();
    }

    [RelayCommand]
    private Task PrintRowSlipAsync(SalaryBoardRow? row) =>
        row is { ShowPrint: true } ? PrintSlipByIdAsync(row.SalaryId!, null) : Task.CompletedTask;

    [RelayCommand]
    private Task PrintSlipAsync(StaffSalary? salary) =>
        salary == null ? Task.CompletedTask : PrintSlipByIdAsync(salary.Id, salary);

    private async Task PrintSlipByIdAsync(string salaryId, StaffSalary? fallback)
    {
        SetBusy(true, "Preparing slip…");
        try
        {
            // Re-fetch for the fully-populated staff (bank/PAN/UPI) the list omits.
            var full = await _staffService.GetSalaryByIdAsync(salaryId) ?? fallback;
            if (full == null) { SetError("Salary record not found."); return; }
            _business ??= await _businessService.GetAsync();
            var data = Models.SalarySlipPrintData.From(full, _business);
            SetBusy(false, string.Empty);
            ShowOwned(new SalarySlipPrintWindow(data));
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    private Task GenerateAllAsync() => RunExclusiveAsync(async () =>
    {
        if (!CanGenerateAll) return;
        var scope = SelectedStore?.Id is { Length: > 0 } ? SelectedStore!.Name : "all stores";
        if (!ShowStorePicker) scope = _authService.CurrentUser?.StoreName ?? "my store";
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
        await LoadBoardAsync();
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
            var paged = await FetchHistoryAsync(CurrentPage, PageSize);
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
        .Currency("Net Payable", s => s.NetPayable, ExportTotal.Sum)
        .Currency("Amount Paid", s => s.AmountPaid, ExportTotal.Sum)
        .Text("Status", s => s.StatusLabel)
        .Text("Mode", s => s.PaymentMode)
        .Build();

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
        if (StoreFilter != null) list.Add(("Store", SelectedStore!.Name));
        if (_exportHistory)
        {
            if (!string.IsNullOrEmpty(FilterStaff?.Id)) list.Add(("Staff", FilterStaff.Name));
            if (!string.IsNullOrEmpty(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
        }
        else if (!string.IsNullOrWhiteSpace(Search)) list.Add(("Search", Search.Trim()));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        if (_exportHistory)
        {
            var paged = await FetchHistoryAsync(page, pageSize);
            return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
        }
        var rows = _exportRows.Skip((page - 1) * pageSize).Take(pageSize).Cast<object>().ToList();
        return new ExportPage(rows, _exportRows.Count);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
