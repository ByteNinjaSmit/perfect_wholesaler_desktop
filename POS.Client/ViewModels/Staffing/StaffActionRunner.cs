using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>
/// Carries out one <see cref="StaffAction"/> for one person: the same rules and confirmations wherever
/// it was clicked. One action at a time (a double click does nothing).
/// </summary>
public class StaffActionRunner : BaseViewModel
{
    private const int LatestSalaries = 10;

    private readonly IStaffService _staffService;
    private readonly IStaffSettlementService _settlements;
    private readonly IBusinessService _businessService;
    private readonly IStaffDialogs _dialogs;

    public StaffRights Rights { get; }

    /// <summary>The pending final salary should be opened (month, when known).</summary>
    public event Action<DateTime?>? SalaryRequested;

    public StaffActionRunner(IStaffService staffService, IStaffSettlementService settlements,
        IBusinessService businessService, IStaffDialogs dialogs, IPermissionService permissions)
    {
        _staffService = staffService;
        _settlements = settlements;
        _businessService = businessService;
        _dialogs = dialogs;
        Rights = new StaffRights(permissions);
    }

    /// <summary>True when something may have changed, so lists and totals must be read again.</summary>
    public async Task<bool> RunAsync(StaffAction action, StaffOverviewRow row)
    {
        var changed = false;
        await RunExclusiveAsync(async () =>
        {
            // The buttons are built from the same rules; this guards a stale menu.
            if (StaffActionRules.For(row, Rights).All(a => a.Action != action)) return;
            ClearError();
            try
            {
                changed = await ExecuteAsync(action, row);
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
                changed = true; // the server's state is unknown: read it again
            }
        });
        return changed;
    }

    private async Task<bool> ExecuteAsync(StaffAction action, StaffOverviewRow row)
    {
        var staff = row.Staff;
        switch (action)
        {
            case StaffAction.MarkPresent:
                return await MarkAsync(staff, AttendanceDayCodes.Present);
            case StaffAction.MarkAbsent:
                return await MarkAbsentAsync(row);
            case StaffAction.CheckOut:
                return await CheckOutAsync(staff);
            case StaffAction.PaySalary:
                return PaySalary(row);
            case StaffAction.GiveAdvance:
                _dialogs.GiveAdvance(staff, row.Advance ?? 0);
                return true;
            case StaffAction.ReceiveBack:
                return await SettleAsync(row, receive: true, goods: false);
            case StaffAction.PayWithGoods:
                return await SettleAsync(row, receive: false, goods: true);
            case StaffAction.GiveBonus:
                return await _dialogs.GiveBonusAsync(staff);
            case StaffAction.SetIncentive:
                return _dialogs.SetIncentive(staff);
            case StaffAction.Edit:
                return _dialogs.StaffForm(staff);
            case StaffAction.Deactivate:
                return _dialogs.Deactivate(staff);
            case StaffAction.Reactivate:
                return Reactivate(staff);
            case StaffAction.PrintLastSlip:
                await PrintLastSlipAsync(staff);
                return false;
            default:
                return false;
        }
    }

    private async Task<bool> MarkAsync(Staff staff, string status)
    {
        var result = await _staffService.MarkAttendanceAsync(
            new MarkAttendanceRequest { StaffId = staff.Id, Status = status });
        return Accepted(result.Success, result.Message, "Failed to record attendance.");
    }

    private async Task<bool> MarkAbsentAsync(StaffOverviewRow row)
    {
        var isIn = StaffActionRules.StateOf(row) is AttendanceBoardRow.CheckedIn or AttendanceBoardRow.CheckedOut;
        if (isIn && !_dialogs.Confirm(
                $"Undo check-in for {row.Staff.Name}?\nThey will be marked Absent today and the in / out times are cleared.",
                "Mark Absent"))
            return false;
        return await MarkAsync(row.Staff, AttendanceDayCodes.Absent);
    }

    private async Task<bool> CheckOutAsync(Staff staff)
    {
        if (!_dialogs.Confirm($"Check out {staff.Name} now?", "Check Out")) return false;
        var result = await _staffService.CheckOutAsync(new CheckOutRequest { StaffId = staff.Id });
        return Accepted(result.Success, result.Message, "Check-out failed.");
    }

    // A refused request usually means the screen is stale, so it is read again either way.
    private bool Accepted(bool success, string message, string failure)
    {
        if (!success) SetError(message.Length > 0 ? message : failure);
        return true;
    }

    private bool PaySalary(StaffOverviewRow row)
    {
        switch (_dialogs.PaySalary(row))
        {
            case StaffPayOutcome.Changed:
                return true;
            case StaffPayOutcome.AdvanceRequested when Rights.GiveAdvance && row.Staff.IsActive:
                _dialogs.GiveAdvance(row.Staff, row.Advance ?? 0);
                return true;
            default:
                return false;
        }
    }

    private async Task<bool> SettleAsync(StaffOverviewRow row, bool receive, bool goods)
    {
        var balance = await BalanceAsync(row);
        if (receive && !balance.HasCredit)
        {
            _dialogs.Info(StaffSettlementConstants.NoCredit, StaffSettlementConstants.ReceiveTitle);
            return true;
        }
        return _dialogs.Settle(balance, receive, goods);
    }

    // The settlement window works from the server's balance, never from the figures on screen.
    private async Task<StaffBalance> BalanceAsync(StaffOverviewRow row)
    {
        var balances = await _settlements.GetBalancesAsync(row.Staff.Name, onlyOpen: false);
        return balances.FirstOrDefault(b => b.StaffId == row.Staff.Id)
            ?? throw new InvalidOperationException("Could not read this person's balance. Please refresh.");
    }

    private bool Reactivate(Staff staff)
    {
        var result = _dialogs.Reactivate(staff);
        if (result.OpenSalary) SalaryRequested?.Invoke(result.SalaryMonth);
        return result.Done;
    }

    private async Task PrintLastSlipAsync(Staff staff)
    {
        var page = await _staffService.GetSalariesAsync(1, LatestSalaries, staff.Id);
        var latest = page.Items.FirstOrDefault(s => s.Status != StaffEnums.StateCancelled);
        if (latest == null)
        {
            _dialogs.Info($"No salary has been generated for {staff.Name} yet.", StaffActionRules.Label(StaffAction.PrintLastSlip));
            return;
        }
        // The single read carries the staff's bank details for the slip.
        var full = await _staffService.GetSalaryByIdAsync(latest.Id) ?? latest;
        _dialogs.PrintSlip(full, await _businessService.GetAsync());
    }
}
