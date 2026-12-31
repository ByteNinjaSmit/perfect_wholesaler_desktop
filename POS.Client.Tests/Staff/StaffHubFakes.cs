using System.IO;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Services.LocalStore;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.Tests.Staffing;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Tests.Staff;

/// <summary>Records which window would have opened and answers as the test says.</summary>
internal sealed class FakeStaffDialogs : IStaffDialogs
{
    public bool ConfirmAnswer { get; set; } = true;
    public bool WindowResult { get; set; } = true;
    public StaffPayOutcome PayOutcome { get; set; } = StaffPayOutcome.Changed;
    public StaffReactivation ReactivateResult { get; set; } = new(true, false, null);

    public List<string> Questions { get; } = new();
    public List<string> Messages { get; } = new();
    public List<Models.Staff?> Forms { get; } = new();
    public List<StaffOverviewRow> Pays { get; } = new();
    public List<Models.Staff> Advances { get; } = new();
    public List<(StaffBalance Balance, bool Receive, bool Goods)> Settlements { get; } = new();
    public List<Models.Staff> Bonuses { get; } = new();
    public List<Models.Staff?> Incentives { get; } = new();
    public List<StaffIncentive> EditedIncentives { get; } = new();
    public List<Models.Staff> Deactivations { get; } = new();
    public List<Models.Staff> Reactivations { get; } = new();
    public List<StaffSalary> Slips { get; } = new();

    public bool Confirm(string message, string title)
    {
        Questions.Add(message);
        return ConfirmAnswer;
    }

    public void Info(string message, string title) => Messages.Add(message);

    public bool StaffForm(Models.Staff? staff)
    {
        Forms.Add(staff);
        return WindowResult;
    }

    public StaffPayOutcome PaySalary(StaffOverviewRow row)
    {
        Pays.Add(row);
        return PayOutcome;
    }

    public void GiveAdvance(Models.Staff staff, decimal advanceOwed) => Advances.Add(staff);

    public bool Settle(StaffBalance balance, bool receive, bool goods)
    {
        Settlements.Add((balance, receive, goods));
        return WindowResult;
    }

    public Task<bool> GiveBonusAsync(Models.Staff staff)
    {
        Bonuses.Add(staff);
        return Task.FromResult(WindowResult);
    }

    public bool SetIncentive(Models.Staff? staff)
    {
        Incentives.Add(staff);
        return WindowResult;
    }

    public bool EditIncentive(StaffIncentive incentive)
    {
        EditedIncentives.Add(incentive);
        return WindowResult;
    }

    public bool Deactivate(Models.Staff staff)
    {
        Deactivations.Add(staff);
        return WindowResult;
    }

    public StaffReactivation Reactivate(Models.Staff staff)
    {
        Reactivations.Add(staff);
        return ReactivateResult;
    }

    public void PrintSlip(StaffSalary salary, Business? business) => Slips.Add(salary);
}

internal static class StaffHubFakes
{
    public static StaffSalaryViewModel Salary(FakeStaffService staff, IPermissionService? permissions = null,
        FakeStaffDialogs? dialogs = null, IStaffIncentiveService? incentives = null, ICashBankService? cashBank = null)
    {
        permissions ??= new FakePermissions();
        dialogs ??= new FakeStaffDialogs();
        return new StaffSalaryViewModel(staff, null!, null!, permissions, null!, new FakeAuth(new UserInfo { Role = "admin" }),
            cashBank ?? new FakeCashBankService(), dialogs,
            new StaffIncentivesViewModel(incentives!, dialogs, permissions, null!));
    }
}

internal sealed class FakeStaffOverview : IStaffOverviewService
{
    public StaffOverview Data { get; set; } = new();
    public List<(string? StoreId, string Status)> Loads { get; } = new();
    public Exception? Error { get; set; }

    public Task<StaffOverview> GetAsync(string? storeId, string status)
    {
        Loads.Add((storeId, status));
        return Error == null ? Task.FromResult(Data) : Task.FromException<StaffOverview>(Error);
    }
}

/// <summary>A Staff screen wired to fakes.</summary>
internal sealed class StaffHubHarness
{
    public static readonly string PreferencesFolder = Path.Combine(Path.GetTempPath(), "pw-staff-tests");

    public FakeStaffService Staff { get; } = new();
    public FakeStaffOverview Overview { get; } = new();
    public FakeStaffDialogs Dialogs { get; } = new();
    public List<StaffBalance> Balances { get; } = new();
    public List<Store> Stores { get; } = new();
    public List<StaffIncentive> IncentiveRows { get; } = new();
    public IPermissionService Permissions { get; init; } = new CreditPermissions(superAdmin: true);
    public string? OwnStoreId { get; init; }

    public StaffScreenPreferences Preferences() =>
        new(new LocalJsonFileStore($"{Guid.NewGuid():N}.json", PreferencesFolder));

    private IAuthService Auth() => new FakeAuth(new UserInfo { FullName = "Owner", StoreId = OwnStoreId });

    private IStaffSettlementService Settlements() => CreditStub.Of<IStaffSettlementService>((name, _) =>
        name == nameof(IStaffSettlementService.GetBalancesAsync) ? Task.FromResult(Balances.ToList()) : null);

    private IStaffIncentiveService Incentives() => CreditStub.Of<IStaffIncentiveService>((name, _) =>
        name == nameof(IStaffIncentiveService.GetPagedAsync)
            ? Task.FromResult(new PagedResponse<StaffIncentive> { Items = IncentiveRows.ToList(), TotalCount = IncentiveRows.Count })
            : null);

    public StaffActionRunner Runner() => new(Staff, Settlements(),
        CreditStub.Of<IBusinessService>((_, _) => Task.FromResult<Business?>(new Business { Name = "Acme" })),
        Dialogs, Permissions);

    // The Attendance and Money History parts have their own tests; here they are only hosted.
    public FakeBoard Board { get; } = new();
    public FakeStaff AttendanceStaff { get; } = new();
    public FakeMoney MoneyRows { get; } = new();
    private StaffAttendanceTabViewModel AttendanceTab() => new(Board, AttendanceStaff, Permissions, new NoopExporter(), () => Sample.Today);
    private StaffMoneyTabViewModel MoneyTab() => new(MoneyRows, new FakeStaff(), Settlements(), new FakeCashBankService(),
        new FakeSlips(), Permissions, new NoopExporter(), () => Sample.Today);
    private StaffMonthCalendarViewModel Calendar() => new(new FakeStaff(), Permissions, () => Sample.Today);
    private StaffPersonMoneyViewModel PersonMoney() => new(MoneyRows, new FakeSlips(), Permissions, () => Sample.Today);

    public StaffPersonPanelViewModel Panel() => new(Staff, Permissions, Calendar(), PersonMoney());

    public StaffOverviewTabViewModel Tab(StaffScreenPreferences? preferences = null) =>
        new(Overview, Runner(), Panel(), Auth(), new NoopExporter(), preferences ?? Preferences());

    public StaffSalaryViewModel Salary()
    {
        var stores = CreditStub.Of<IStoreService>((_, _) => Task.FromResult(Stores.ToList()));
        return new StaffSalaryViewModel(Staff, stores, null!, Permissions, new NoopExporter(), Auth(),
            new FakeCashBankService(), Dialogs,
            new StaffIncentivesViewModel(Incentives(), Dialogs, Permissions, new NoopExporter()));
    }

    public StaffHubViewModel Hub() => new(Permissions, Auth(),
        CreditStub.Of<IStoreService>((_, _) => Task.FromResult(Stores.ToList())), Dialogs,
        Tab(), AttendanceTab(), Salary(), MoneyTab());

    public static StaffOverviewRow Row(string id, string name, string state = AttendanceBoardRow.NotMarked,
        decimal due = 0, decimal advance = 0, bool left = false, string role = "salesman",
        string? salaryId = null, int cycles = 1) => new()
    {
        Staff = new Models.Staff
        {
            Id = id, Name = name, StaffCode = "EMP-" + id, Role = role, SalaryAmount = 15000, Mobile = "9876543210",
            Status = left ? "inactive" : "active", ExitDate = left ? "2027-01-10" : null,
            StoreRef = new PopulatedRef { Id = "s1", Name = "PERFECT WHOLESALER SANGAMNER" },
        },
        Today = left ? null : new StaffTodayState
        {
            State = state,
            CheckInAt = state is AttendanceBoardRow.CheckedIn or AttendanceBoardRow.CheckedOut ? "2027-03-01T03:32:00.000Z" : null,
            CheckOutAt = state == AttendanceBoardRow.CheckedOut ? "2027-03-01T12:40:00.000Z" : null,
        },
        Cycle = left ? null : new StaffCycleState
        {
            PeriodStart = "2027-02-15", PeriodEnd = "2027-03-16", DueDate = "2027-03-17",
            DayNumber = 15, Days = 30, Present = 13, Absent = 2, Earned = 6500,
        },
        SalaryDue = due <= 0 && salaryId == null ? null : new StaffSalaryDue
        {
            Amount = due, Cycles = cycles, IsEstimate = salaryId == null,
            Oldest = new StaffDueCycle
            {
                PeriodStart = "2027-01-16", PeriodEnd = "2027-02-14", DueDate = "2027-02-15",
                State = salaryId == null ? "not_generated" : "pending", SalaryId = salaryId,
            },
        },
        Advance = advance,
    };

    public void Load(params StaffOverviewRow[] rows)
    {
        Overview.Data = new StaffOverview
        {
            Today = "2027-03-01",
            Rows = rows.ToList(),
            Totals = new StaffOverviewTotals
            {
                Staff = rows.Length,
                SalaryDue = rows.Sum(r => r.SalaryDue?.Amount ?? 0),
                SalaryDueCount = rows.Count(r => r.SalaryDue?.Amount > 0),
                Advance = rows.Sum(r => r.Advance ?? 0),
                AdvanceCount = rows.Count(r => r.Advance > 0),
            },
        };
    }
}
