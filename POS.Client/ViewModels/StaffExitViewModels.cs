using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels;

/// <summary>"This person left": leaving date and reason, then the final salary becomes due.</summary>
public partial class DeactivateStaffViewModel : BaseViewModel
{
    private readonly IStaffService _staffService;
    private readonly Staff _staff;

    public string StaffName => _staff.Name;
    public DateTime? EarliestDate { get; }
    public DateTime LatestDate { get; } = IstDateTime.Today;
    public string Warning =>
        $"{_staff.Name} will be removed from attendance, billing (salesman) and new advances / incentives. " +
        "Their login (if any) is disabled immediately. History and outstanding salary stay; " +
        "the salary for days worked up to the leaving date becomes due now.";

    [ObservableProperty] private DateTime? _leavingDate;
    [ObservableProperty] private string _reason = string.Empty;

    /// <summary>Message to show after a successful deactivation.</summary>
    public string ResultMessage { get; private set; } = string.Empty;

    /// <summary>Yes / no question (message, title); replaceable for tests.</summary>
    public Func<string, string, bool> Confirm { get; set; } = DialogService.Confirm;

    public event Action? Completed;

    public DeactivateStaffViewModel(IStaffService staffService, Staff staff)
    {
        _staffService = staffService;
        _staff = staff;
        EarliestDate = AttendanceDayCodes.ParseDayKey(staff.JoiningDate);
        _leavingDate = LatestDate;
    }

    /// <summary>Null when the form can be submitted.</summary>
    public string? Validate()
    {
        if (LeavingDate is not { } date) return "Choose the leaving date.";
        if (date.Date > LatestDate) return "Leaving date cannot be in the future.";
        if (EarliestDate is { } joined && date.Date < joined)
            return $"Leaving date cannot be before the joining date ({StaffDates.Long(joined)}).";
        return null;
    }

    [RelayCommand]
    private Task SubmitAsync() => RunExclusiveAsync(async () =>
    {
        if (Validate() is { } problem) { SetError(problem); return; }
        if (!Confirm($"Mark {_staff.Name} as left on {StaffDates.Long(LeavingDate!.Value)}?", "Deactivate Staff")) return;

        SetBusy(true, "Deactivating…");
        try
        {
            var result = await _staffService.DeactivateAsync(_staff.Id, new DeactivateStaffRequest
            {
                LeavingDate = AttendanceDayCodes.DayKey(LeavingDate!.Value),
                Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
            });
            if (!result.Success)
            {
                SetError(result.Message.Length > 0 ? result.Message : "Could not deactivate the staff member.");
                return;
            }
            ResultMessage = result.Data?.FinalCycle is { } cycle
                ? $"{_staff.Name} is marked as left.\nFinal salary {cycle.RangeLabel} is now due in Salary & Payroll."
                : $"{_staff.Name} is marked as left.";
            SetBusy(false);
            Completed?.Invoke();
        }
        catch (Exception ex) { SetError(ex.Message); }
    });
}

/// <summary>"This person is back": a new salary cycle starts on the rejoin date.</summary>
public partial class ReactivateStaffViewModel : BaseViewModel
{
    public const string FinalSalaryPendingCode = "STAFF_FINAL_SALARY_PENDING";

    private readonly IStaffService _staffService;
    private readonly Staff _staff;

    public string StaffName => _staff.Name;
    public string LeftLabel => _staff.LeftLabel;
    public DateTime? EarliestDate { get; }
    public DateTime LatestDate { get; } = IstDateTime.Today;

    [ObservableProperty] private DateTime? _rejoinDate;
    [ObservableProperty] private bool _enableLogin = true;
    /// <summary>Filled when the final salary has to be generated first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingSalary))]
    private string _pendingSalaryText = string.Empty;

    public bool HasPendingSalary => PendingSalaryText.Length > 0;
    /// <summary>The caller offers the button only to users who can open Salary &amp; Payroll.</summary>
    public bool CanOpenSalary { get; }
    /// <summary>Due month of the salary that blocks reactivation.</summary>
    public DateTime? PendingSalaryMonth { get; private set; }

    /// <summary>Raised on success (true) or when the user asks to open Salary &amp; Payroll (false).</summary>
    public event Action<bool>? Completed;

    public ReactivateStaffViewModel(IStaffService staffService, Staff staff, bool canOpenSalary)
    {
        _staffService = staffService;
        _staff = staff;
        CanOpenSalary = canOpenSalary;
        EarliestDate = AttendanceDayCodes.ParseDayKey(staff.ExitDate)?.AddDays(1);
        _rejoinDate = LatestDate;
    }

    public string? Validate()
    {
        if (RejoinDate is not { } date) return "Choose the rejoin date.";
        if (date.Date > LatestDate) return "Rejoin date cannot be in the future.";
        if (EarliestDate is { } earliest && date.Date < earliest)
            return $"Rejoin date must be after the leaving date ({StaffDates.Long(earliest.AddDays(-1))}).";
        return null;
    }

    [RelayCommand]
    private Task SubmitAsync() => RunExclusiveAsync(async () =>
    {
        if (Validate() is { } problem) { SetError(problem); return; }
        PendingSalaryText = string.Empty;
        SetBusy(true, "Reactivating…");
        try
        {
            var result = await _staffService.ReactivateAsync(_staff.Id, new ReactivateStaffRequest
            {
                RejoinDate = AttendanceDayCodes.DayKey(RejoinDate!.Value),
                EnableLogin = EnableLogin,
            });
            if (result.Success) { SetBusy(false); Completed?.Invoke(true); }
            else if (result.Code == FinalSalaryPendingCode) { SetBusy(false); ShowPendingSalary(result.RawDetails); }
            else SetError(result.Message.Length > 0 ? result.Message : "Could not reactivate the staff member.");
        }
        catch (Exception ex) { SetError(ex.Message); }
    });

    private void ShowPendingSalary(JsonElement? details)
    {
        string? Text(string name) =>
            details is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) ? v.GetString() : null;

        var start = AttendanceDayCodes.ParseDayKey(Text("periodStart"));
        var end = AttendanceDayCodes.ParseDayKey(Text("periodEnd"));
        // A final cycle is due on the leaving date, a full cycle the day after it ends.
        var isFinal = end != null && end == AttendanceDayCodes.ParseDayKey(_staff.ExitDate);
        PendingSalaryMonth = end is { } e ? AttendanceDayCodes.MonthStart(isFinal ? e : e.AddDays(1)) : null;
        var period = start != null && end != null ? $" ({StaffDates.Long(start.Value)} to {StaffDates.Long(end.Value)})" : string.Empty;
        PendingSalaryText = $"Generate the final salary{period} first.";
    }

    [RelayCommand]
    private void OpenSalary() => Completed?.Invoke(false);
}
