using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Staff;

public class SalaryDashboardTests
{
    // ── Board filters, totals, cards ───────────────────────────────
    private static SalaryBoardRow Row(string id, string name, string role = "salesman", string state = "pending",
        decimal amount = 1000, decimal paid = 0, bool locked = false, string? storeId = null, string due = "2027-03-17") => new()
    {
        RowKey = id,
        Staff = new SalaryBoardStaff { Id = id, Name = name, Role = role, StoreId = storeId, StaffCode = "C-" + id, SalaryAmount = 15000 },
        PeriodStart = "2027-02-15",
        PeriodEnd = "2027-03-16",
        DueDate = due,
        State = state,
        SalaryId = state == StaffEnums.StateNotGenerated ? null : "sal-" + id,
        Amount = amount,
        AmountPaid = paid,
        AmountDue = state == StaffEnums.StatePaid ? 0 : amount - paid,
        Locked = locked,
        IsEstimate = state == StaffEnums.StateNotGenerated,
        Policy = new SalaryBoardPolicy
        {
            CanPay = (state is "pending" or "partial") && !locked,
            CanGenerate = state == StaffEnums.StateNotGenerated,
            CanPrint = state != StaffEnums.StateNotGenerated,
        },
    };

    private static SalaryBoard Board(params SalaryBoardRow[] rows) => new()
    {
        Rows = rows.ToList(),
        Stats = new SalaryBoardStats
        {
            TotalPayable = rows.Sum(r => r.Amount),
            Paid = rows.Sum(r => r.AmountPaid),
            Remaining = rows.Sum(r => r.Amount - r.AmountPaid),
            Counts = new SalaryBoardCounts { Pending = rows.Count(r => r.State == "pending") },
        },
    };

    private static async Task<(StaffSalaryViewModel Vm, FakeStaffService Staff, FakeStaffDialogs Dialogs)> Load(
        bool canPay, params SalaryBoardRow[] rows)
    {
        var staff = new FakeStaffService { Board = () => Board(rows) };
        var dialogs = new FakeStaffDialogs();
        var vm = StaffHubFakes.Salary(staff, new FakePermissions { Allow = canPay }, dialogs);
        await vm.LoadBoardAsync();
        return (vm, staff, dialogs);
    }

    private static Task<(StaffSalaryViewModel Vm, FakeStaffService Staff, FakeStaffDialogs Dialogs)> LoadMixed() => Load(true,
        Row("a", "Asha", "cashier", amount: 1000),
        Row("b", "Bala", "salesman", state: "partial", amount: 2000, paid: 500, due: "2027-03-10"),
        Row("c", "Chitra", "salesman", state: "paid", amount: 3000, paid: 3000),
        Row("d", "Dev", "helper", amount: 4000, locked: true),
        Row("e", "Esha", "helper", state: StaffEnums.StateNotGenerated, amount: 5000));

    [Fact]
    public async Task Filters_NarrowRowsAndFooter_AndResetRestoresThem()
    {
        var (vm, _, _) = await LoadMixed();
        Assert.Equal(new[] { "All staff", "Cashier", "Helper", "Salesman" }, vm.RolePills.Select(p => p.Label));
        Assert.Equal("₹15,000.00", vm.FilteredNetText);

        vm.SelectRoleCommand.Execute(vm.RolePills.Single(p => p.Value == "salesman"));
        Assert.Equal("Showing 2 staff", vm.ShowingText);
        Assert.Equal("₹5,000.00", vm.FilteredNetText);

        vm.BoardStatus = vm.BoardStatusOptions.Single(o => o.Value == StaffEnums.StatePaid);
        Assert.Equal("Chitra", Assert.Single(vm.Rows).Staff.Name);

        // The search box belongs to the Staff screen: the tab's reset leaves it alone.
        vm.Search = "Chitra";
        Assert.True(vm.ShowResetFilters == false);
        vm.ResetFiltersCommand.Execute(null);
        Assert.Equal("Chitra", Assert.Single(vm.Rows).Staff.Name);
        vm.Search = string.Empty;
        Assert.Equal(5, vm.Rows.Count);
        Assert.False(vm.HasActiveFilters);

        vm.BoardStatus = vm.BoardStatusOptions.Single(o => o.Value == StaffSalaryViewModel.LockedFilter);
        Assert.Equal("Dev", Assert.Single(vm.Rows).Staff.Name);
        vm.ResetFiltersCommand.Execute(null);
        vm.Search = "cashier";
        Assert.Equal("Asha", Assert.Single(vm.Rows).Staff.Name);
    }

    [Fact]
    public async Task Cards_ShowLockedHoldsAndTheOldestUnpaidDueDate()
    {
        var (vm, _, _) = await LoadMixed();

        Assert.Equal("₹15,000.00", vm.TotalPayrollText);
        Assert.StartsWith("₹3,500.00 paid • ₹11,500.00 remaining", vm.TotalPayrollCaption);
        Assert.Equal("1 locked", vm.LockedBadge);
        Assert.Equal("10-Mar-2027", vm.NextPayoutText);
        Assert.Equal("5", vm.ActiveStaffText);
    }

    [Fact]
    public async Task Selection_TakesOnlyPayableRows_AndDropsHiddenOnes()
    {
        var (vm, _, _) = await LoadMixed();

        vm.AllSelected = true;
        Assert.Equal(2, vm.SelectedCount);      // Asha and Bala; paid, locked and not generated cannot be ticked
        Assert.Contains("₹2,500.00", vm.SelectionText);

        vm.Rows.Single(r => r.Staff.Id == "a").IsSelected = false;
        Assert.Null(vm.AllSelected);

        vm.Search = "Asha";                     // hides Bala, who was ticked
        vm.Search = string.Empty;
        Assert.False(vm.HasSelection);

        vm.AllSelected = true;
        vm.ClearSelectionCommand.Execute(null);
        Assert.Equal(0, vm.SelectedCount);
    }

    [Fact]
    public async Task WithoutThePayRight_NothingIsSelectableAndNoBatchOpens()
    {
        var (vm, staff, _) = await Load(false, Row("a", "Asha"));
        var opened = false;
        vm.ShowRunPayroll = _ => opened = true;

        vm.AllSelected = true;
        await vm.RunPayrollCommand.ExecuteAsync(null);

        Assert.Equal(0, vm.SelectedCount);
        Assert.False(opened);
        Assert.Empty(staff.Payments);
    }

    [Fact]
    public async Task PaySelected_SendsOnlyTheTickedRows_AndReloadsTheBoard()
    {
        var (vm, staff, _) = await LoadMixed();
        vm.ShowRunPayroll = batch =>
        {
            batch.Confirm = (_, _) => true;
            batch.RunCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        };
        vm.Rows.Single(r => r.Staff.Id == "b").IsSelected = true;
        var loads = staff.BoardLoads;

        await vm.PaySelectedCommand.ExecuteAsync(null);

        var payment = Assert.Single(staff.Payments);
        Assert.Equal(("sal-b", 1500m), (payment.Id, payment.Request.Amount!.Value));
        Assert.Equal(loads + 1, staff.BoardLoads);
    }

    [Fact]
    public async Task RunPayroll_UsesTheWholeMonth_NotOnlyTheFilteredRows()
    {
        var (vm, _, _) = await LoadMixed();
        RunPayrollViewModel? batch = null;
        vm.ShowRunPayroll = b => batch = b;
        vm.Search = "Chitra";

        await vm.RunPayrollCommand.ExecuteAsync(null);

        Assert.Equal(2, batch!.SalaryCount);
        Assert.Equal(3, batch.SkippedCount);
        Assert.Equal(2500m, batch.BatchTotal);
        Assert.Equal(new[] { "Already paid", "Locked", "Salary not generated yet" },
            batch.Skipped.Select(s => s.Reason).OrderBy(r => r));
    }

    [Fact]
    public async Task EditStaff_OpensThatPersonsForm()
    {
        var (vm, staff, dialogs) = await LoadMixed();
        var row = vm.Rows[0];
        staff.People.Add(new Models.Staff { Id = row.Staff.Id, Name = row.Staff.Name });

        await vm.EditStaffCommand.ExecuteAsync(row);

        Assert.Equal(row.Staff.Id, Assert.Single(dialogs.Forms)!.Id);
    }

    // ── Batch pay ──────────────────────────────────────────────────
    private static List<SalaryBoardRow> Payable(params (string Id, decimal Amount)[] rows) =>
        rows.Select(r => Row(r.Id, r.Id.ToUpperInvariant(), amount: r.Amount).ApplyRights(true, true)).ToList();

    private static async Task<RunPayrollViewModel> Batch(FakeStaffService staff, List<SalaryBoardRow> rows, params Account[] accounts)
    {
        var cashBank = new FakeCashBankService { OnGetAccounts = (_, _) => Task.FromResult(accounts.ToList()) };
        var vm = new RunPayrollViewModel(staff, cashBank, rows, "Run Payroll", "March") { Confirm = (_, _) => true };
        await vm.InitCommand.ExecuteAsync(null);
        return vm;
    }

    private static Account Cash(decimal balance = 100000) =>
        new() { Id = "drawer", Name = "Drawer", Type = CashEnums.AccountCash, CurrentBalance = balance };

    [Fact]
    public async Task Batch_ListsSuccessesAndFailures_AndKeepsGoing()
    {
        var staff = new FakeStaffService
        {
            OnPay = (id, _) => id switch
            {
                "sal-b" => Task.FromResult(new ApiResponse<StaffSalary> { Success = false, Message = "Insufficient balance in Drawer" }),
                "sal-c" => throw new InvalidOperationException("Server unreachable"),
                _ => Task.FromResult(new ApiResponse<StaffSalary> { Success = true }),
            },
        };
        var vm = await Batch(staff, Payable(("a", 100), ("b", 200), ("c", 300), ("d", 400)), Cash(500));
        Assert.Contains("Drawer holds ₹500.00", vm.BalanceWarning);

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(4, staff.Payments.Count);
        Assert.All(staff.Payments, p => Assert.Equal("drawer", p.Request.AccountId));
        Assert.Equal(new[] { true, false, false, true }, vm.Outcomes.Select(o => o.Succeeded));
        Assert.Equal("Insufficient balance in Drawer", vm.Outcomes[1].Message);
        Assert.Equal("Server unreachable", vm.Outcomes[2].Message);
        Assert.Equal("Paid 2 of 4 salary(ies): ₹500.00. 2 failed.", vm.SummaryText);
        Assert.True(vm.IsDone);
        Assert.True(vm.Attempted);
    }

    [Fact]
    public async Task Batch_NeverPaysTwice_OnDoubleClickOrRerun()
    {
        var gate = new TaskCompletionSource<ApiResponse<StaffSalary>>();
        var staff = new FakeStaffService { OnPay = (_, _) => gate.Task };
        var vm = await Batch(staff, Payable(("a", 100)), Cash());

        var first = vm.RunCommand.ExecuteAsync(null);
        var second = vm.RunCommand.ExecuteAsync(null);
        Assert.True(vm.IsRunning);
        gate.SetResult(new ApiResponse<StaffSalary> { Success = true });
        await Task.WhenAll(first, second);
        await vm.RunCommand.ExecuteAsync(null);

        Assert.Single(staff.Payments);
        Assert.False(vm.RunCommand.CanExecute(null));
    }

    [Fact]
    public async Task Batch_WithoutAnAccount_DoesNotMarkNonCashSalariesPaid()
    {
        var staff = new FakeStaffService();
        var vm = await Batch(staff, Payable(("a", 100)), Cash());
        vm.PayMode = StaffEnums.PayModeOptions.Single(o => o.Value == "upi");

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Empty(staff.Payments);
        Assert.False(Assert.Single(vm.Outcomes).Succeeded);
    }

    [Fact]
    public async Task Batch_NotConfirmed_PaysNothing()
    {
        var staff = new FakeStaffService();
        var vm = await Batch(staff, Payable(("a", 100)), Cash());
        vm.Confirm = (_, _) => false;

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Empty(staff.Payments);
        Assert.False(vm.Attempted);
    }

    [Fact]
    public async Task SinglePay_RequiresAnAccountForNonCashModes()
    {
        var vm = new PaySalaryViewModel(new FakeStaffService(), new FakeCashBankService(), Payable(("a", 100))[0]);
        await vm.InitCommand.ExecuteAsync(null);
        Assert.Null(vm.Validate());          // cash falls back to the store drawer on the server

        vm.PayMode = StaffEnums.PayModeOptions.Single(o => o.Value == "bank");

        Assert.NotNull(vm.Validate());
    }

    // ── Payslip ────────────────────────────────────────────────────
    [Fact]
    public void Payslip_EarningsMinusDeductionsEqualsNet()
    {
        var salary = new StaffSalary
        {
            Id = "0123456789abcdef", Basic = 13000, PerDayRate = 500, PayableDays = 26, Bonus = 500, Incentive = 200,
            DeductionAdvance = 1000, DeductionPenalty = 100, NetPayable = 12600, DaysWorked = 26, DaysAbsent = 4,
        };

        var slip = SalaryPayslip.From(salary, new Business { Name = "Acme" }, new SalaryBoardStaff { SalaryAmount = 15000, Role = "cashier" });

        Assert.Equal("Acme", slip.Slip.FirmName);
        Assert.Equal("89ABCDEF", slip.SlipRef);
        Assert.Equal("Cashier", slip.Designation);
        Assert.Equal(2000m, slip.Deductions.Single(l => l.Label == "Loss of pay").Amount);
        Assert.Equal(salary.NetPayable, slip.Earnings.Sum(l => l.Amount) - slip.Deductions.Sum(l => l.Amount));
    }

    [Fact]
    public void Payslip_AfterARaise_ShowsWhatWasEarned()
    {
        var salary = new StaffSalary { Basic = 13000, PerDayRate = 500, NetPayable = 13000 };

        var slip = SalaryPayslip.From(salary, null, new SalaryBoardStaff { SalaryAmount = 18000 });

        Assert.Equal("Earned salary", slip.Earnings[0].Label);
        Assert.DoesNotContain(slip.Deductions, l => l.Label == "Loss of pay");
    }

    [Fact]
    public void Row_ShowsTheRealCycleLengthAndIndianMoney()
    {
        var row = Row("a", "Asha", amount: 123456);
        row.PeriodEnd = "2027-02-24";           // final cycle cut short at the leaving date
        row.Additions = 1500;

        Assert.Equal("of 10", row.DaysOfLabel);
        Assert.Equal("₹1,23,456.00", row.NetLabel);
        Assert.Equal("+₹1,500.00", row.AdditionsLabel);
        Assert.Equal("—", row.DeductionsLabel);
    }
}

internal sealed class FakePermissions : IPermissionService
{
    public bool Allow { get; set; } = true;
    public bool IsSuperAdmin => false;
    public bool IsCentralUser => true;
    public bool CanUseWarehouseModule(string module, PermissionAction action) => Allow;
    public bool Can(string module, PermissionAction action) => Allow;
    public bool CanCreate(string module) => Allow;
    public bool CanRead(string module) => true;
    public bool CanUpdate(string module) => Allow;
    public bool CanDelete(string module) => Allow;
    public bool CanExport(string module) => Allow;
    public bool HasModule(string module) => true;
}

/// <summary>Only the payroll board and salary payment are scripted.</summary>
internal sealed class FakeStaffService : IStaffService
{
    public Func<SalaryBoard> Board { get; set; } = () => new SalaryBoard();
    public int BoardLoads { get; private set; }
    public List<(string Id, PaySalaryRequest Request)> Payments { get; } = new();
    public Func<string, PaySalaryRequest, Task<ApiResponse<StaffSalary>>> OnPay { get; set; } =
        (_, _) => Task.FromResult(new ApiResponse<StaffSalary> { Success = true });

    public Task<ApiResponse<SalaryBoard>> GetSalaryBoardAsync(string month, string? storeId = null)
    {
        BoardLoads++;
        return Task.FromResult(new ApiResponse<SalaryBoard> { Success = true, Data = Board() });
    }

    public Task<ApiResponse<StaffSalary>> PaySalaryAsync(string id, PaySalaryRequest request)
    {
        Payments.Add((id, request));
        return OnPay(id, request);
    }

    public List<Models.Staff> People { get; } = new();
    public Func<GenerateSalaryRequest, Task<ApiResponse<SalaryPreview>>>? OnPreview { get; set; }
    public Func<GenerateSalaryRequest, Task<ApiResponse<StaffSalary>>>? OnGenerate { get; set; }
    public Func<string, RegenerateSalaryRequest, Task<ApiResponse<StaffSalary>>>? OnRegenerate { get; set; }
    public Func<string, StaffSalary?>? OnSalary { get; set; }
    public List<StaffSalary> Salaries { get; } = new();
    public List<GenerateSalaryRequest> Previews { get; } = new();
    public List<GenerateSalaryRequest> Generated { get; } = new();
    public List<(string Id, RegenerateSalaryRequest Request)> Regenerated { get; } = new();
    public List<MarkAttendanceRequest> Marks { get; } = new();
    public List<string> CheckOuts { get; } = new();
    public List<StaffSaveRequest> Saved { get; } = new();

    private static Task<ApiResponse<T>> Ok<T>(T data) => Task.FromResult(new ApiResponse<T> { Success = true, Data = data });

    public Task<PagedResponse<Models.Staff>> GetPagedAsync(int page = 1, int pageSize = 30, string? search = null, string? role = null,
        string? status = null, string? storeId = null, bool includePayroll = false) =>
        Task.FromResult(new PagedResponse<Models.Staff>
        {
            Items = People.ToList(), TotalCount = People.Count, Page = 1, PageSize = pageSize,
        });
    public Task<ApiResponse<Models.Staff>> CreateAsync(StaffSaveRequest request)
    {
        Saved.Add(request);
        return Ok(new Models.Staff { Id = "new", Name = request.Name });
    }

    public Task<ApiResponse<Models.Staff>> UpdateAsync(string id, StaffSaveRequest request)
    {
        Saved.Add(request);
        return Ok(new Models.Staff { Id = id, Name = request.Name });
    }
    public Task<ApiResponse<DeactivateStaffResult>> DeactivateAsync(string id, DeactivateStaffRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Models.Staff>> ReactivateAsync(string id, ReactivateStaffRequest request) => throw new NotSupportedException();
    public Task<PagedResponse<StaffAttendance>> GetAttendanceAsync(int page = 1, int pageSize = 50, string? staffId = null,
        string? status = null, string? startDate = null, string? endDate = null, string? storeId = null) => throw new NotSupportedException();
    public Task<ApiResponse<StaffAttendance>> MarkAttendanceAsync(MarkAttendanceRequest request)
    {
        Marks.Add(request);
        return Ok(new StaffAttendance());
    }

    public Task<ApiResponse<StaffAttendance>> CheckOutAsync(CheckOutRequest request)
    {
        CheckOuts.Add(request.StaffId);
        return Ok(new StaffAttendance());
    }
    public Task<ApiResponse<AttendanceTodayBoard>> GetAttendanceTodayAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<PagedResponse<StaffSalary>> GetSalariesAsync(int page = 1, int pageSize = 30, string? staffId = null,
        string? status = null, string? startDate = null, string? endDate = null, string? storeId = null) =>
        Task.FromResult(new PagedResponse<StaffSalary>
        {
            Items = Salaries.ToList(), TotalCount = Salaries.Count, Page = 1, PageSize = pageSize,
        });

    public Task<StaffSalary?> GetSalaryByIdAsync(string id) =>
        OnSalary == null ? throw new NotSupportedException() : Task.FromResult(OnSalary(id));

    public Task<ApiResponse<SalaryPreview>> PreviewSalaryAsync(GenerateSalaryRequest request)
    {
        Previews.Add(request);
        return OnPreview?.Invoke(request) ?? throw new NotSupportedException();
    }

    public Task<ApiResponse<StaffSalary>> GenerateSalaryAsync(GenerateSalaryRequest request)
    {
        Generated.Add(request);
        return OnGenerate?.Invoke(request) ?? throw new NotSupportedException();
    }
    public Task<ApiResponse<PayrollBatchResult>> GeneratePayrollBatchAsync(GeneratePayrollBatchRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> SetSalaryLockAsync(string id, bool lockIt) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> RegenerateSalaryAsync(string id, RegenerateSalaryRequest request)
    {
        Regenerated.Add((id, request));
        return OnRegenerate?.Invoke(id, request) ?? throw new NotSupportedException();
    }
    public Task<ApiResponse<StaffSalary>> CancelSalaryAsync(string id, string reason) => throw new NotSupportedException();
}
