using POS.Client.Models;

namespace POS.Client.ViewModels.Staffing;

/// <summary>What happened in the one-step Pay Salary window.</summary>
public enum StaffPayOutcome
{
    None,
    /// <summary>A salary was generated or paid.</summary>
    Changed,
    /// <summary>Nothing was due and the user asked to give an advance instead.</summary>
    AdvanceRequested,
}

/// <summary>Result of the reactivate window: rejoined, or sent to the pending final salary.</summary>
public sealed record StaffReactivation(bool Done, bool OpenSalary, DateTime? SalaryMonth)
{
    public static StaffReactivation Cancelled { get; } = new(false, false, null);
}

/// <summary>Every window the Staff screen opens, behind one seam so the view models can be tested.</summary>
public interface IStaffDialogs
{
    bool Confirm(string message, string title);
    void Info(string message, string title);
    /// <summary>Add (null) or edit a person; true when saved.</summary>
    bool StaffForm(Staff? staff);
    StaffPayOutcome PaySalary(StaffOverviewRow row);
    void GiveAdvance(Staff staff, decimal advanceOwed);
    /// <summary>Receive an advance back, or settle what we owe (optionally in goods); true when recorded.</summary>
    bool Settle(StaffBalance balance, bool receive, bool goods);
    /// <summary>True when a bonus was recorded.</summary>
    Task<bool> GiveBonusAsync(Staff staff);
    /// <summary>Set this month's incentive; null lets the window ask for the person.</summary>
    bool SetIncentive(Staff? staff);
    bool EditIncentive(StaffIncentive incentive);
    bool Deactivate(Staff staff);
    StaffReactivation Reactivate(Staff staff);
    void PrintSlip(StaffSalary salary, Business? business);
}
