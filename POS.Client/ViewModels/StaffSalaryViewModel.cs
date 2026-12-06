using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;

namespace POS.Client.ViewModels;

public partial class StaffSalaryViewModel : BaseViewModel, IExportableList
{
    private readonly IStaffService _staffService;
    private readonly IStoreService _storeService;
    private readonly IBusinessService _businessService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 30;

    // Cached firm profile for the salary-slip header (loaded once).
    private Models.Business? _business;

    // ── Generate (single) ───────────────────────────────────────────
    [ObservableProperty] private Staff? _selectedStaff;
    [ObservableProperty] private DateTime _periodStart = new(POS.Client.Helpers.IstDateTime.Today.Year, POS.Client.Helpers.IstDateTime.Today.Month, 1);
    [ObservableProperty] private DateTime _periodEnd = new DateTime(POS.Client.Helpers.IstDateTime.Today.Year, POS.Client.Helpers.IstDateTime.Today.Month, 1).AddMonths(1).AddDays(-1);
    [ObservableProperty] private decimal _bonus;
    [ObservableProperty] private decimal _overtime;
    [ObservableProperty] private decimal _penalty;
    [ObservableProperty] private decimal _deductionOther;
    [ObservableProperty] private bool _autoDeductAdvances = true;
    [ObservableProperty] private string _notes = string.Empty;

    // ── Preview (dry run of the selected staff's salary) ────────────
    private const int PreviewDebounceMs = 300;
    private CancellationTokenSource? _previewCts;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    private SalaryPreview? _preview;
    [ObservableProperty] private bool _isPreviewLoading;
    [ObservableProperty] private string _previewError = string.Empty;
    public bool HasPreview => Preview != null;

    // ── Batch ───────────────────────────────────────────────────────
    [ObservableProperty] private Store? _batchStore;
    [ObservableProperty] private bool _batchAutoDeduct = true;

    // ── Payment panel (selected row) ────────────────────────────────
    [ObservableProperty] private StaffSalary? _selectedSalary;
    [ObservableProperty] private StaffEnums.Option? _payMode;
    [ObservableProperty] private decimal _payAmount;
    [ObservableProperty] private string _payNote = string.Empty;

    // ── List / filter / pagination ──────────────────────────────────
    [ObservableProperty] private Staff? _filterStaff;
    [ObservableProperty] private StaffEnums.Option? _filterStatus;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<StaffSalary> Salaries { get; } = new();
    public ObservableCollection<Staff> StaffList { get; } = new();
    public ObservableCollection<Staff> StaffFilters { get; } = new();
    public ObservableCollection<Store> BatchStores { get; } = new();
    public IReadOnlyList<StaffEnums.Option> PayModeOptions => StaffEnums.PayModeOptions;
    public ObservableCollection<StaffEnums.Option> StatusFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.StaffSalary);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffSalary);
    public bool HasSelection => SelectedSalary != null;

    public StaffSalaryViewModel(IStaffService staffService, IStoreService storeService,
        IBusinessService businessService, IPermissionService permissions, ITabularExportService exporter)
    {
        _staffService = staffService;
        _storeService = storeService;
        _businessService = businessService;
        _permissions = permissions;
        _exporter = exporter;
        _payMode = StaffEnums.PayModeOptions.FirstOrDefault();

        StatusFilters.Add(new StaffEnums.Option { Value = string.Empty, Label = "All Status" });
        foreach (var s in StaffEnums.SalaryStatusOptions) StatusFilters.Add(s);
        _filterStatus = StatusFilters.FirstOrDefault();
    }

    partial void OnSelectedStaffChanged(Staff? value) => SchedulePreview();
    partial void OnPeriodStartChanged(DateTime value) => SchedulePreview();
    partial void OnPeriodEndChanged(DateTime value) => SchedulePreview();
    partial void OnBonusChanged(decimal value) => SchedulePreview();
    partial void OnOvertimeChanged(decimal value) => SchedulePreview();
    partial void OnPenaltyChanged(decimal value) => SchedulePreview();
    partial void OnDeductionOtherChanged(decimal value) => SchedulePreview();
    partial void OnAutoDeductAdvancesChanged(bool value) => SchedulePreview();

    private GenerateSalaryRequest BuildSalaryRequest() => new()
    {
        StaffId = SelectedStaff?.Id ?? string.Empty,
        PeriodStart = PeriodStart.ToString("yyyy-MM-dd"),
        PeriodEnd = PeriodEnd.ToString("yyyy-MM-dd"),
        Bonus = Bonus,
        Overtime = Overtime,
        Penalty = Penalty,
        DeductionOther = DeductionOther,
        AutoDeductAdvances = AutoDeductAdvances,
        Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
    };

    /// <summary>Reload the salary preview shortly after the inputs settle (latest request wins).</summary>
    private void SchedulePreview()
    {
        _previewCts?.Cancel();
        Preview = null;
        PreviewError = string.Empty;
        if (SelectedStaff == null || string.IsNullOrEmpty(SelectedStaff.Id)) return;
        if (PeriodEnd < PeriodStart || (PeriodEnd - PeriodStart).TotalDays > 31) return;

        var cts = new CancellationTokenSource();
        _previewCts = cts;
        _ = LoadPreviewAsync(BuildSalaryRequest(), cts.Token);
    }

    private async Task LoadPreviewAsync(GenerateSalaryRequest request, CancellationToken ct)
    {
        try
        {
            await Task.Delay(PreviewDebounceMs, ct);
            IsPreviewLoading = true;
            var result = await _staffService.PreviewSalaryAsync(request);
            if (ct.IsCancellationRequested) return;
            if (result.Success && result.Data != null) Preview = result.Data;
            else PreviewError = result.Message.Length > 0 ? result.Message : "Could not load the salary preview.";
        }
        catch (TaskCanceledException) { /* superseded by a newer input */ }
        catch (Exception ex) { if (!ct.IsCancellationRequested) PreviewError = ex.Message; }
        finally { if (!ct.IsCancellationRequested) IsPreviewLoading = false; }
    }

    private bool CanGenerate() => Preview != null && Preview.AlreadyGenerated == null;

    partial void OnSelectedSalaryChanged(StaffSalary? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        if (value != null)
        {
            PayAmount = value.AmountDue;
            PayNote = string.Empty;
        }
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadLookupsAsync();
        await LoadSalariesAsync();
    }

    private async Task LoadLookupsAsync()
    {
        try
        {
            var paged = await _staffService.GetPagedAsync(1, 200, status: "active", includePayroll: true);
            StaffList.Clear();
            StaffFilters.Clear();
            StaffFilters.Add(new Staff { Id = string.Empty, Name = "— All Staff —" });
            foreach (var s in paged.Items) { StaffList.Add(s); StaffFilters.Add(s); }
            FilterStaff ??= StaffFilters.FirstOrDefault();
        }
        catch (Exception ex) { SetError(ex.Message); }

        try
        {
            var stores = await _storeService.GetAllAsync();
            BatchStores.Clear();
            BatchStores.Add(new Store { Id = string.Empty, Name = "— All Stores —" });
            BatchStores.Add(new Store { Id = "null", Name = "— Central (no store) —" });
            foreach (var s in stores) BatchStores.Add(s);
            BatchStore ??= BatchStores.FirstOrDefault();
        }
        catch { /* optional */ }

        try { _business ??= await _businessService.GetAsync(); }
        catch { /* slip header falls back to defaults */ }
    }

    [RelayCommand]
    public async Task PrintSlipAsync(StaffSalary? salary)
    {
        salary ??= SelectedSalary;
        if (salary == null) { SetError("Select a salary record to print."); return; }

        SetBusy(true, "Preparing slip…");
        try
        {
            // Re-fetch for the fully-populated staff (bank/PAN/UPI) the list omits.
            var full = await _staffService.GetSalaryByIdAsync(salary.Id) ?? salary;
            _business ??= await _businessService.GetAsync();
            var data = Models.SalarySlipPrintData.From(full, _business);
            SetBusy(false, string.Empty);

            var window = new Views.Staff.SalarySlipPrintWindow(data)
            {
                Owner = System.Windows.Application.Current.MainWindow,
            };
            window.ShowDialog();
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    public async Task GenerateAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to generate salary."); return; }
        if (SelectedStaff == null || string.IsNullOrEmpty(SelectedStaff.Id))
        {
            SetError("Please select a staff member.");
            return;
        }
        if (PeriodEnd < PeriodStart) { SetError("Period end cannot be before start."); return; }
        if ((PeriodEnd - PeriodStart).TotalDays > 31) { SetError("Salary period cannot be longer than one month (31 days)."); return; }

        if (Preview == null) { SetError("Wait for the salary preview to load."); return; }
        if (Preview.AlreadyGenerated != null) { SetError("Salary is already generated for an overlapping period."); return; }
        if (!DialogService.Confirm(
                $"Generate salary for {SelectedStaff.Name} up to {Preview.AsOfLabel}?\nNet payable: ₹{Preview.NetPayable:N2}",
                "Generate Salary"))
            return;

        var request = BuildSalaryRequest();

        SetBusy(true, "Generating salary…");
        try
        {
            var result = await _staffService.GenerateSalaryAsync(request);
            if (result.Success) { SetBusy(false, "Salary generated."); SchedulePreview(); await LoadSalariesAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Generation failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task GenerateBatchAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to generate payroll."); return; }
        if (PeriodEnd < PeriodStart) { SetError("Period end cannot be before start."); return; }
        if ((PeriodEnd - PeriodStart).TotalDays > 31) { SetError("Salary period cannot be longer than one month (31 days)."); return; }
        if (!DialogService.Confirm(
                $"Generate payroll for all active staff ({BatchStore?.Name}) for {PeriodStart:dd-MMM} – {PeriodEnd:dd-MMM-yyyy}?",
                "Batch Payroll"))
            return;

        // "" => all stores (omit); "null" => central only; else specific store id.
        string? storeId = string.IsNullOrEmpty(BatchStore?.Id) ? null : BatchStore!.Id;
        var request = new GeneratePayrollBatchRequest
        {
            PeriodStart = PeriodStart.ToString("yyyy-MM-dd"),
            PeriodEnd = PeriodEnd.ToString("yyyy-MM-dd"),
            AutoDeductAdvances = BatchAutoDeduct,
            StoreId = storeId,
        };

        SetBusy(true, "Generating payroll batch…");
        try
        {
            var result = await _staffService.GeneratePayrollBatchAsync(request);
            if (result.Success && result.Data != null)
            {
                var r = result.Data;
                SetBusy(false, $"Payroll: {r.Created} generated, {r.Skipped} skipped, {r.Failed} failed.");
                DialogService.Info(
                    $"Total staff: {r.Total}\nGenerated: {r.Created}\nSkipped (already done): {r.Skipped}\nFailed: {r.Failed}",
                    "Batch Payroll Complete");
                await LoadSalariesAsync();
            }
            else SetError(result.Message.Length > 0 ? result.Message : "Batch generation failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task PayAsync()
    {
        if (SelectedSalary == null) { SetError("Select a salary record to pay."); return; }
        if (!CanUpdate) { SetError("You don't have permission to pay salary."); return; }
        if (SelectedSalary.Locked) { SetError("Salary is locked. Unlock before paying."); return; }
        if (!SelectedSalary.IsPayable) { SetError("This salary is already settled or cancelled."); return; }

        var due = SelectedSalary.AmountDue;
        // Zero-due salaries still need a closing call to settle advances/incentives.
        if (due > 0 && (PayAmount <= 0 || PayAmount > due + 0.01m))
        {
            SetError($"Payment must be between 0 and the due amount (₹{due:N2}).");
            return;
        }

        var request = new PaySalaryRequest
        {
            PaymentMode = PayMode?.Value ?? "cash",
            Amount = due > 0 ? PayAmount : null,
            Note = string.IsNullOrWhiteSpace(PayNote) ? null : PayNote.Trim(),
        };

        SetBusy(true, "Recording payment…");
        try
        {
            var result = await _staffService.PaySalaryAsync(SelectedSalary.Id, request);
            if (result.Success) { SetBusy(false, "Salary payment recorded."); SelectedSalary = null; await LoadSalariesAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Payment failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task ToggleLockAsync(StaffSalary? salary)
    {
        salary ??= SelectedSalary;
        if (salary == null) return;
        if (!CanUpdate) { SetError("You don't have permission to lock salary."); return; }

        SetBusy(true, salary.Locked ? "Unlocking…" : "Locking…");
        try
        {
            var result = await _staffService.SetSalaryLockAsync(salary.Id, !salary.Locked);
            if (result.Success) { SetBusy(false, salary.Locked ? "Unlocked." : "Locked."); await LoadSalariesAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Lock toggle failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand] public void SelectSalary(StaffSalary? salary) => SelectedSalary = salary;

    [RelayCommand]
    public void ClearForm()
    {
        SelectedStaff = null;
        Bonus = Overtime = Penalty = DeductionOther = 0;
        AutoDeductAdvances = true;
        Notes = string.Empty;
        ClearError();
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadSalariesAsync(); }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadSalariesAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadSalariesAsync();
    }

    private async Task LoadSalariesAsync()
    {
        SetBusy(true, "Loading salaries…");
        try
        {
            var paged = await _staffService.GetSalariesAsync(
                CurrentPage, PageSize,
                staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
                status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value);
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

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.StaffSalary);

    public string ExportTitle => "Staff Salaries";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffSalary>()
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

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!string.IsNullOrEmpty(FilterStaff?.Id)) list.Add(("Staff", FilterStaff.Name));
        if (!string.IsNullOrEmpty(FilterStatus?.Value)) list.Add(("Status", FilterStatus.Label));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var paged = await _staffService.GetSalariesAsync(
            page, pageSize,
            staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
            status: string.IsNullOrEmpty(FilterStatus?.Value) ? null : FilterStatus!.Value);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
