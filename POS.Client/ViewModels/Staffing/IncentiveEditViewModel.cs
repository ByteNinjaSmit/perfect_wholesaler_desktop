using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>A person's monthly sales incentive: target, achievement (or "take from sales") and bonus.</summary>
public partial class IncentiveEditViewModel : BaseViewModel
{
    private const decimal MaxPercent = 100;
    private const int StaffPickerSize = 200;

    private readonly IStaffIncentiveService _incentives;
    private readonly IStaffService _staffService;
    private readonly IPermissionService _permissions;
    private readonly string? _fixedStaffId;
    private bool _ready;
    private int _existingVersion;

    public ObservableCollection<Staff> StaffOptions { get; } = new();
    public IReadOnlyList<AttendanceMonthOption> MonthOptions { get; private set; } = Array.Empty<AttendanceMonthOption>();
    public string FixedStaffName { get; }
    public bool CanChooseStaff => _fixedStaffId == null;

    [ObservableProperty] private Staff? _selectedStaff;
    [ObservableProperty] private DateTime _month = AttendanceDayCodes.MonthStart(IstDateTime.Today);
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PayoutText))]
    private decimal _target;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PayoutText))]
    private decimal _achievement;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PayoutText))]
    private decimal _bonusPercent;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PayoutText))]
    private decimal _bonusFlat;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _hint = string.Empty;

    public bool CanSave => _permissions.CanCreate(AppModules.StaffIncentive);
    public bool Saved { get; private set; }
    public event Action? Completed;

    /// <summary>Live payout preview — mirrors the server's calculator.</summary>
    public decimal Payout => Target <= 0 || Achievement < Target
        ? 0
        : Math.Round(BonusFlat + Achievement * BonusPercent / MaxPercent, 2);

    public string PayoutText => ExportFormatting.FormatInr(Payout);

    private string? StaffId => _fixedStaffId ?? SelectedStaff?.Id;

    public IncentiveEditViewModel(IStaffIncentiveService incentives, IStaffService staffService,
        IPermissionService permissions, Staff? staff = null, StaffIncentive? existing = null)
    {
        _incentives = incentives;
        _staffService = staffService;
        _permissions = permissions;
        _fixedStaffId = existing?.StaffRef?.Id ?? staff?.Id;
        FixedStaffName = existing?.StaffName ?? staff?.Name ?? string.Empty;
        if (existing != null)
        {
            if (DateTime.TryParse(existing.Month + "-01", out var month)) _month = month;
            Fill(existing);
        }
        var current = AttendanceDayCodes.MonthStart(IstDateTime.Today);
        MonthOptions = Enumerable.Range(0, 13).Select(i => current.AddMonths(-i))
            .Append(_month).Distinct().OrderByDescending(m => m)
            .Select(m => new AttendanceMonthOption { Month = m }).ToList();
    }

    [RelayCommand]
    public async Task InitAsync()
    {
        if (CanChooseStaff)
        {
            try
            {
                var page = await _staffService.GetPagedAsync(1, StaffPickerSize, status: StaffEnums.StaffActive);
                StaffOptions.Clear();
                foreach (var s in page.Items) StaffOptions.Add(s);
            }
            catch (Exception ex) { SetError(ex.Message); }
        }
        _ready = true;
        await LoadExistingAsync();
    }

    partial void OnMonthChanged(DateTime value)
    {
        if (_ready) _ = LoadExistingAsync();
    }

    partial void OnSelectedStaffChanged(Staff? value)
    {
        if (_ready) _ = LoadExistingAsync();
    }

    // Saving replaces the month's record, so what is already there is shown first.
    private async Task LoadExistingAsync()
    {
        var version = ++_existingVersion;
        Hint = string.Empty;
        if (StaffId is not { Length: > 0 } id) return;
        try
        {
            var page = await _incentives.GetPagedAsync(1, 1, staffId: id, month: MonthKey);
            if (version != _existingVersion) return;
            var found = page.Items.FirstOrDefault();
            Fill(found);
            Hint = found == null ? string.Empty
                : found.Settled ? "This month's incentive is already settled."
                : "An incentive is already saved for this month. Saving replaces it.";
        }
        catch (Exception ex) { if (version == _existingVersion) SetError(ex.Message); }
    }

    private void Fill(StaffIncentive? incentive)
    {
        Target = incentive?.Target ?? 0;
        Achievement = incentive?.Achievement ?? 0;
        BonusPercent = incentive?.BonusPercent ?? 0;
        BonusFlat = incentive?.BonusFlat ?? 0;
        Notes = incentive?.Notes ?? string.Empty;
    }

    private string MonthKey => StaffDates.MonthKey(Month);

    /// <summary>Takes the salesman's recorded sales of the month as the achievement.</summary>
    [RelayCommand]
    private Task TakeFromSalesAsync() => RunExclusiveAsync(async () =>
    {
        ClearError();
        if (StaffId is not { Length: > 0 } id) { SetError("Select a staff member first."); return; }
        try
        {
            var result = await _incentives.GetAchievementAsync(id, MonthKey);
            if (result is { BillCount: > 0 })
            {
                Achievement = result.Achievement;
                Hint = $"{ExportFormatting.FormatInr(result.Achievement)} from {result.BillCount} bill(s).";
            }
            else Hint = "No sales recorded for this salesman in the selected month.";
        }
        catch (Exception ex) { SetError(ex.Message); }
    });

    [RelayCommand]
    private Task SaveAsync() => RunExclusiveAsync(async () =>
    {
        ClearError();
        if (!CanSave) { SetError("You don't have permission to save incentives."); return; }
        if (StaffId is not { Length: > 0 } id) { SetError("Please select a staff member."); return; }
        if (BonusPercent < 0 || BonusPercent > MaxPercent) { SetError("Bonus % must be between 0 and 100."); return; }

        SetBusy(true, "Saving…");
        try
        {
            var result = await _incentives.UpsertAsync(new UpsertIncentiveRequest
            {
                StaffId = id,
                Month = MonthKey,
                Target = Target,
                Achievement = Achievement,
                BonusPercent = BonusPercent,
                BonusFlat = BonusFlat,
                Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
            });
            if (result.Success) { Saved = true; Completed?.Invoke(); }
            else SetError(result.Message.Length > 0 ? result.Message : "Save failed.");
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { SetBusy(false); }
    });
}
