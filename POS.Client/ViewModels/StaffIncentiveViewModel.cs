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

public partial class StaffIncentiveViewModel : BaseViewModel, IExportableList
{
    private readonly IStaffIncentiveService _incentiveService;
    private readonly IStaffService _staffService;
    private readonly IPermissionService _permissions;
    private readonly ITabularExportService _exporter;

    private const int PageSize = 30;

    // ── Upsert form ─────────────────────────────────────────────────
    [ObservableProperty] private Staff? _selectedStaff;
    [ObservableProperty] private DateTime _month = POS.Client.Helpers.IstDateTime.Today;
    [ObservableProperty] private decimal _target;
    [ObservableProperty] private decimal _achievement;
    [ObservableProperty] private decimal _bonusPercent;
    [ObservableProperty] private decimal _bonusFlat;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private decimal _computedPreview;

    // ── List / filter / pagination ──────────────────────────────────
    [ObservableProperty] private Staff? _filterStaff;
    [ObservableProperty] private DateTime? _filterMonth;
    [ObservableProperty] private bool _showOnlyPending;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private bool _hasNextPage;
    [ObservableProperty] private bool _hasPrevPage;

    public ObservableCollection<StaffIncentive> Incentives { get; } = new();
    public ObservableCollection<Staff> StaffList { get; } = new();
    public ObservableCollection<Staff> StaffFilters { get; } = new();

    public bool CanCreate => _permissions.CanCreate(AppModules.StaffIncentive);
    public bool CanUpdate => _permissions.CanUpdate(AppModules.StaffIncentive);

    public StaffIncentiveViewModel(IStaffIncentiveService incentiveService, IStaffService staffService, IPermissionService permissions, ITabularExportService exporter)
    {
        _incentiveService = incentiveService;
        _staffService = staffService;
        _permissions = permissions;
        _exporter = exporter;
    }

    // Live payout preview — mirrors server IncentiveCalculator.
    partial void OnTargetChanged(decimal value) => RecomputePreview();
    partial void OnAchievementChanged(decimal value) => RecomputePreview();
    partial void OnBonusPercentChanged(decimal value) => RecomputePreview();
    partial void OnBonusFlatChanged(decimal value) => RecomputePreview();

    private void RecomputePreview()
    {
        if (Target <= 0 || Achievement < Target) { ComputedPreview = 0; return; }
        var percentComponent = Achievement * BonusPercent / 100m;
        ComputedPreview = Math.Round(BonusFlat + percentComponent, 2);
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        await LoadStaffAsync();
        await LoadIncentivesAsync();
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
    public async Task SaveAsync()
    {
        if (!CanCreate) { SetError("You don't have permission to save incentives."); return; }
        if (SelectedStaff == null || string.IsNullOrEmpty(SelectedStaff.Id))
        {
            SetError("Please select a staff member.");
            return;
        }
        if (BonusPercent < 0 || BonusPercent > 100) { SetError("Bonus % must be between 0 and 100."); return; }

        var request = new UpsertIncentiveRequest
        {
            StaffId = SelectedStaff.Id,
            Month = Month.ToString("yyyy-MM"),
            Target = Target,
            Achievement = Achievement,
            BonusPercent = BonusPercent,
            BonusFlat = BonusFlat,
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
        };

        SetBusy(true, "Saving incentive…");
        try
        {
            var result = await _incentiveService.UpsertAsync(request);
            if (result.Success) { SetBusy(false, "Incentive saved."); ClearForm(); await LoadIncentivesAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public async Task SettleAsync(StaffIncentive? incentive)
    {
        if (incentive == null) return;
        if (!CanUpdate) { SetError("You don't have permission to settle incentives."); return; }
        if (incentive.Settled) { SetError("Incentive already settled."); return; }
        if (!DialogService.Confirm(
                $"Settle incentive of ₹{incentive.ComputedAmount:N2} for {incentive.StaffName} ({incentive.Month})?",
                "Settle Incentive"))
            return;

        SetBusy(true, "Settling…");
        try
        {
            var result = await _incentiveService.SettleAsync(incentive.Id);
            if (result.Success) { SetBusy(false, "Incentive settled."); await LoadIncentivesAsync(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Settle failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public void EditIncentive(StaffIncentive? incentive)
    {
        if (incentive == null) return;
        SelectedStaff = StaffList.FirstOrDefault(s => s.Id == incentive.StaffRef?.Id);
        Month = DateTime.TryParse(incentive.Month + "-01", out var m) ? m : POS.Client.Helpers.IstDateTime.Today;
        Target = incentive.Target;
        Achievement = incentive.Achievement;
        BonusPercent = incentive.BonusPercent;
        BonusFlat = incentive.BonusFlat;
        Notes = incentive.Notes;
        SetBusy(false, $"Editing: {incentive.StaffName} ({incentive.Month})");
    }

    // Pull the salesman's recorded sales total for the month into Achievement.
    [RelayCommand]
    public async Task FetchAchievementAsync()
    {
        if (SelectedStaff == null || string.IsNullOrEmpty(SelectedStaff.Id))
        {
            SetError("Select a staff member first.");
            return;
        }

        SetBusy(true, "Fetching sales achievement…");
        try
        {
            var result = await _incentiveService.GetAchievementAsync(SelectedStaff.Id, Month.ToString("yyyy-MM"));
            if (result != null && result.BillCount > 0)
            {
                Achievement = result.Achievement;
                SetBusy(false, $"Achievement ₹{result.Achievement:N2} from {result.BillCount} bill(s).");
            }
            else
            {
                SetBusy(false, "No sales recorded for this salesman in the selected month.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, StatusMessage); }
    }

    [RelayCommand]
    public void ClearForm()
    {
        SelectedStaff = null;
        Month = POS.Client.Helpers.IstDateTime.Today;
        Target = Achievement = BonusPercent = BonusFlat = 0;
        Notes = string.Empty;
        ClearError();
    }

    [RelayCommand] public async Task SearchAsync() { CurrentPage = 1; await LoadIncentivesAsync(); }

    [RelayCommand]
    public async Task NextPageAsync()
    {
        if (!HasNextPage) return;
        CurrentPage++;
        await LoadIncentivesAsync();
    }

    [RelayCommand]
    public async Task PrevPageAsync()
    {
        if (!HasPrevPage) return;
        CurrentPage--;
        await LoadIncentivesAsync();
    }

    private async Task LoadIncentivesAsync()
    {
        SetBusy(true, "Loading incentives…");
        try
        {
            var paged = await _incentiveService.GetPagedAsync(
                CurrentPage, PageSize,
                staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
                month: FilterMonth?.ToString("yyyy-MM"),
                settled: ShowOnlyPending ? false : null);
            Incentives.Clear();
            foreach (var i in paged.Items) Incentives.Add(i);
            TotalCount = paged.TotalCount;
            TotalPages = Math.Max(1, paged.TotalPages);
            HasNextPage = CurrentPage < TotalPages;
            HasPrevPage = CurrentPage > 1;
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false, string.Empty); }
    }

    // ── Export (Excel / PDF) ───────────────────────────────────────────
    public bool CanExport => _permissions.CanExport(AppModules.StaffIncentive);

    public string ExportTitle => "Staff Incentives";

    public IReadOnlyList<ExportColumn> ExportColumns { get; } = ExportColumnBuilder.For<StaffIncentive>()
        .Text("Month", i => i.Month)
        .Text("Staff", i => i.StaffName)
        .Currency("Target", i => i.Target, ExportTotal.Sum)
        .Currency("Achievement", i => i.Achievement, ExportTotal.Sum)
        .Percent("Bonus %", i => i.BonusPercent)
        .Currency("Bonus Flat", i => i.BonusFlat, ExportTotal.Sum)
        .Currency("Payout", i => i.ComputedAmount, ExportTotal.Sum)
        .Text("Status", i => i.StatusLabel)
        .Build();

    public IReadOnlyList<(string, string)> ExportFilterSummary()
    {
        var list = new List<(string, string)>();
        if (!string.IsNullOrEmpty(FilterStaff?.Id)) list.Add(("Staff", FilterStaff.Name));
        if (FilterMonth.HasValue) list.Add(("Month", FilterMonth.Value.ToString("yyyy-MM")));
        if (ShowOnlyPending) list.Add(("Status", "Pending only"));
        return list;
    }

    public async Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct)
    {
        var paged = await _incentiveService.GetPagedAsync(
            page, pageSize,
            staffId: string.IsNullOrEmpty(FilterStaff?.Id) ? null : FilterStaff!.Id,
            month: FilterMonth?.ToString("yyyy-MM"),
            settled: ShowOnlyPending ? false : null);
        return new ExportPage(paged.Items.Cast<object>().ToList(), paged.TotalCount);
    }

    [RelayCommand]
    private Task ExportExcelAsync() => _exporter.ExportAsync(this, ExportFileType.Excel);

    [RelayCommand]
    private Task ExportPdfAsync() => _exporter.ExportAsync(this, ExportFileType.Pdf);
}
