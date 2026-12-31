using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Export;
using POS.Client.Services.Export;

namespace POS.Client.Tests.Staffing;

/// <summary>Rights by "module:action"; everything is allowed until denied.</summary>
internal sealed class Rights : IPermissionService
{
    private readonly HashSet<string> _denied = new();

    public bool Central { get; set; } = true;
    public Rights Deny(string module, params PermissionAction[] actions)
    {
        foreach (var action in actions.Length > 0 ? actions : Enum.GetValues<PermissionAction>())
            _denied.Add($"{module}:{action}");
        return this;
    }

    public bool IsSuperAdmin => false;
    public bool IsCentralUser => Central;
    public bool Can(string module, PermissionAction action) => !_denied.Contains($"{module}:{action}");
    public bool CanUseWarehouseModule(string module, PermissionAction action) => Central && Can(module, action);
    public bool CanCreate(string module) => Can(module, PermissionAction.Create);
    public bool CanRead(string module) => Can(module, PermissionAction.Read);
    public bool CanUpdate(string module) => Can(module, PermissionAction.Update);
    public bool CanDelete(string module) => Can(module, PermissionAction.Delete);
    public bool CanExport(string module) => Can(module, PermissionAction.Export);
    public bool HasModule(string module) => CanRead(module);
}

/// <summary>Made-up people and marks, with long names to test the room.</summary>
internal static class Sample
{
    public static readonly DateTime Today = new(2026, 12, 15);

    public static readonly string[] Names =
    {
        "Asha Patil", "Balasaheb Dnyaneshwar Kulkarni-Deshmukh", "Chetan More", "Deepali Venkatraman Subramaniam",
        "Eknath Jadhav", "Farida Shaikh", "Ganesh Ramchandra Gaikwad Patil", "Hemant Pawar", "Indira Nair",
        "Jitendra Shivaji Wagh", "Kavita Sonawane", "Laxman Bhosale", "Meena Kshirsagar", "Nitin Aher",
    };

    public static AttendanceBoardRow Row(string id, string name, string state = AttendanceBoardRow.NotMarked) => new()
    {
        Staff = new AttendanceBoardStaff
        {
            Id = id, Name = name, StaffCode = "EMP" + id.PadLeft(3, '0'), Role = "salesman", StoreName = "Sangamner",
        },
        State = state,
        Attendance = state == AttendanceBoardRow.NotMarked ? null : new AttendanceBoardEntry
        {
            Status = state == AttendanceBoardRow.MarkedAbsent ? "absent" : "present",
            CheckInAt = state == AttendanceBoardRow.MarkedAbsent ? null : "2026-12-15T03:45:00.000Z",
            CheckOutAt = state == AttendanceBoardRow.CheckedOut ? "2026-12-15T12:30:00.000Z" : null,
        },
    };

    /// <summary>A mix of every state.</summary>
    public static AttendanceTodayBoard Board() => new()
    {
        Rows = Names.Select((name, i) => Row((i + 1).ToString(), name, (i % 4) switch
        {
            0 => AttendanceBoardRow.CheckedIn,
            1 => AttendanceBoardRow.NotMarked,
            2 => AttendanceBoardRow.MarkedAbsent,
            _ => AttendanceBoardRow.CheckedOut,
        })).ToList(),
    };

    public static AttendanceRegister Register(DateTime month)
    {
        var rows = Names.Select((name, i) =>
        {
            var marks = new Dictionary<string, string>();
            var last = DateTime.DaysInMonth(month.Year, month.Month);
            for (var d = 1; d <= last; d++)
            {
                var date = new DateTime(month.Year, month.Month, d);
                if (date > Today || (d + i) % 11 == 0 || (i == 2 && d < 7)) continue;
                marks[date.ToString("yyyy-MM-dd")] = (d + i) % 7 == 0 ? "absent" : "present";
            }
            return new RegisterRow
            {
                Staff = new RegisterStaff
                {
                    Id = (i + 1).ToString(), Name = name, StaffCode = "EMP" + (i + 1).ToString().PadLeft(3, '0'),
                    JoiningDate = i == 2 ? "2026-12-07" : "2025-01-01", Status = i == 3 ? "inactive" : "active",
                    ExitDate = i == 3 ? "2026-12-09" : null,
                },
                Marks = marks,
                Present = marks.Values.Count(v => v == "present"),
                Absent = marks.Values.Count(v => v == "absent"),
            };
        }).ToList();
        return new AttendanceRegister { Rows = rows };
    }

    public static StaffMoneyRow Money(int i, string kind, decimal amount, string direction, string method = "cash",
        decimal? open = null, string? name = null) => new()
    {
        Id = "m" + i, Date = "2026-12-" + (1 + i % 14).ToString("00") + "T06:30:00.000Z", Kind = kind,
        Staff = new StaffMoneyPerson { Id = "s" + i % Names.Length, Name = name ?? Names[i % Names.Length], StaffCode = "EMP00" + i },
        Amount = amount, Direction = direction, Method = method,
        AccountName = method == "cash" ? "Sangamner Cash Drawer" : method == "bank" ? "HDFC Current Account 4821" : null,
        Note = i % 3 == 0 ? "Festival time, to be cut from the next two salaries" : null,
        ByName = "Admin", SourceId = "src" + i, Open = open,
    };

    public static List<StaffMoneyRow> MoneyRows() => new()
    {
        Money(0, "salary_paid", 18500, "out", "bank"),
        Money(1, "advance_given", 5000, "out", open: 3500),
        Money(2, "advance_returned", 1500, "in"),
        Money(3, "advance_cut", 2000, "none", "salary"),
        Money(4, "bonus", 1250000, "out", "upi"),
        Money(5, "goods", 860, "none", "exchange"),
        Money(6, "advance_given", 12000, "none", "opening", open: 12000),
        Money(7, "advance_given", 3000, "out", open: 0),
    };
}

internal sealed class FakeBoard : IStaffAttendanceBoardService
{
    public Func<DateTime, string?, Task<AttendanceTodayBoard>> OnDay { get; set; } = (_, _) => Task.FromResult(Sample.Board());
    public Func<DateTime, string?, Task<AttendanceRegister>> OnRegister { get; set; } =
        (month, _) => Task.FromResult(Sample.Register(month));
    public AttendanceBulkResult Result { get; set; } = new() { Changed = 1 };
    public List<(DateTime Date, string? Store)> DayLoads { get; } = new();
    public List<(DateTime Month, string? Store)> RegisterLoads { get; } = new();
    public List<AttendanceBulkRequest> Bulks { get; } = new();
    public List<string?> CheckOutAlls { get; } = new();

    public Task<AttendanceTodayBoard> GetDayAsync(DateTime date, string? storeId = null)
    {
        DayLoads.Add((date, storeId));
        return OnDay(date, storeId);
    }

    public Task<AttendanceBulkResult> MarkBulkAsync(AttendanceBulkRequest request)
    {
        Bulks.Add(request);
        return Task.FromResult(Result);
    }

    public Task<AttendanceBulkResult> CheckOutAllAsync(string? storeId = null)
    {
        CheckOutAlls.Add(storeId);
        return Task.FromResult(Result);
    }

    public Task<AttendanceRegister> GetRegisterAsync(DateTime month, string? storeId = null)
    {
        RegisterLoads.Add((month, storeId));
        return OnRegister(month, storeId);
    }
}

/// <summary>Only what the attendance, calendar and money screens use.</summary>
internal sealed class FakeStaff : IStaffService
{
    public List<MarkAttendanceRequest> Marks { get; } = new();
    public List<CheckOutRequest> CheckOuts { get; } = new();
    public string? Refuse { get; set; }
    public Func<string?, string?, string?, Task<List<StaffAttendance>>> OnAttendance { get; set; } =
        (_, _, _) => Task.FromResult(new List<StaffAttendance>());
    public List<Models.Staff> People { get; } = new();

    private Task<ApiResponse<StaffAttendance>> Reply(string status, bool checkedOut = false) =>
        Task.FromResult(Refuse != null
            ? new ApiResponse<StaffAttendance> { Success = false, Message = Refuse }
            : new ApiResponse<StaffAttendance>
            {
                Success = true,
                Data = new StaffAttendance
                {
                    Status = status,
                    CheckInAt = status == "present" ? "2026-12-15T03:45:00.000Z" : null,
                    CheckOutAt = checkedOut ? "2026-12-15T12:30:00.000Z" : null,
                },
            });

    public Task<ApiResponse<StaffAttendance>> MarkAttendanceAsync(MarkAttendanceRequest request)
    {
        Marks.Add(request);
        return Reply(request.Status);
    }

    public Task<ApiResponse<StaffAttendance>> CheckOutAsync(CheckOutRequest request)
    {
        CheckOuts.Add(request);
        return Reply("present", checkedOut: true);
    }

    public async Task<PagedResponse<StaffAttendance>> GetAttendanceAsync(int page = 1, int pageSize = 50,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null)
    {
        var items = await OnAttendance(staffId, startDate, endDate);
        return new PagedResponse<StaffAttendance> { Items = items, TotalCount = items.Count };
    }

    public Task<PagedResponse<Models.Staff>> GetPagedAsync(int page = 1, int pageSize = 30, string? search = null,
        string? role = null, string? status = null, string? storeId = null, bool includePayroll = false) =>
        Task.FromResult(new PagedResponse<Models.Staff> { Items = People.ToList(), TotalCount = People.Count });

    public Task<ApiResponse<Models.Staff>> CreateAsync(StaffSaveRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Models.Staff>> UpdateAsync(string id, StaffSaveRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<DeactivateStaffResult>> DeactivateAsync(string id, DeactivateStaffRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<Models.Staff>> ReactivateAsync(string id, ReactivateStaffRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<AttendanceTodayBoard>> GetAttendanceTodayAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<PagedResponse<StaffSalary>> GetSalariesAsync(int page = 1, int pageSize = 30, string? staffId = null,
        string? status = null, string? startDate = null, string? endDate = null, string? storeId = null) => throw new NotSupportedException();
    public Task<StaffSalary?> GetSalaryByIdAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<SalaryPreview>> PreviewSalaryAsync(GenerateSalaryRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> GenerateSalaryAsync(GenerateSalaryRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<PayrollBatchResult>> GeneratePayrollBatchAsync(GeneratePayrollBatchRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> PaySalaryAsync(string id, PaySalaryRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> SetSalaryLockAsync(string id, bool lockIt) => throw new NotSupportedException();
    public Task<ApiResponse<SalaryBoard>> GetSalaryBoardAsync(string month, string? storeId = null) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> RegenerateSalaryAsync(string id, RegenerateSalaryRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSalary>> CancelSalaryAsync(string id, string reason) => throw new NotSupportedException();
}

internal sealed class FakeMoney : IStaffMoneyService
{
    public List<StaffMoneyRow> All { get; set; } = Sample.MoneyRows();
    public List<(StaffMoneyQuery Query, int Page, int Limit)> Calls { get; } = new();
    public Func<StaffMoneyQuery, int, int, Task<StaffMoneyPage>>? On { get; set; }
    /// <summary>Kinds the signed-in user may not see.</summary>
    public HashSet<string> Hidden { get; } = new();

    public Task<StaffMoneyPage> GetAsync(StaffMoneyQuery query, int page, int limit)
    {
        Calls.Add((query, page, limit));
        return On?.Invoke(query, page, limit) ?? Task.FromResult(Page(query, page, limit));
    }

    public StaffMoneyPage Page(StaffMoneyQuery query, int page, int limit)
    {
        var rows = All.Where(r => !Hidden.Contains(r.Kind)
            && (query.Kind == null || r.Kind == query.Kind)
            && (query.StaffId == null || r.Staff.Id == query.StaffId)).ToList();
        var totals = StaffMoneyTotals.Of(rows);
        if (Hidden.Contains("bonus")) totals.Bonus = null;
        return new StaffMoneyPage
        {
            Rows = rows.Skip((page - 1) * limit).Take(limit).ToList(),
            Totals = totals, Page = page, Limit = limit, Total = rows.Count,
            TotalPages = Math.Max(1, (int)Math.Ceiling(rows.Count / (double)limit)),
        };
    }
}

internal sealed class FakeSlips : ISalarySlipLauncher
{
    public List<string> Opened { get; } = new();
    public Task ShowAsync(string salaryId)
    {
        Opened.Add(salaryId);
        return Task.CompletedTask;
    }
}

internal sealed class FakeSettlements : IStaffSettlementService
{
    public List<StaffBalance> Balances { get; } = new();
    public List<string?> Searches { get; } = new();

    public Task<List<StaffBalance>> GetBalancesAsync(string? search = null, bool onlyOpen = false)
    {
        Searches.Add(search);
        return Task.FromResult(Balances.ToList());
    }

    public Task<List<StaffSettlementRecord>> GetSettlementsAsync(string staffId) => Task.FromResult(new List<StaffSettlementRecord>());
    public Task<StaffGoodsInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSettlementRecord>> CreateAsync(CreateStaffSettlementRequest request) => throw new NotSupportedException();
    public Task<ApiResponse<StaffSettlementRecord>> ReceiveAsync(CreateStaffSettlementRequest request) => throw new NotSupportedException();
}

internal sealed class FakeAdvances : ICashAdvanceService
{
    public List<CreateAdvanceRequest> Created { get; } = new();
    public List<CashAdvance> All { get; } = new();
    public List<(int Page, string? Status, string? Type)> Lists { get; } = new();
    public Func<CreateAdvanceRequest, Task<ApiResponse<CashAdvance>>> OnCreate { get; set; } =
        _ => Task.FromResult(new ApiResponse<CashAdvance> { Success = true });

    public Task<ApiResponse<CashAdvance>> CreateAsync(CreateAdvanceRequest request)
    {
        Created.Add(request);
        return OnCreate(request);
    }

    public Task<PagedResponse<CashAdvance>> GetPagedAsync(int page = 1, int pageSize = 30, string? status = null,
        string? counterpartyType = null, string? counterpartyId = null, string? startDate = null, string? endDate = null,
        string? storeId = null)
    {
        Lists.Add((page, status, counterpartyType));
        var rows = All.Where(a => status == null || a.Status == status).ToList();
        return Task.FromResult(new PagedResponse<CashAdvance>
        {
            Items = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            TotalCount = rows.Count, Page = page, PageSize = pageSize,
        });
    }

    public Task<AdvanceStats?> GetStatsAsync(string? storeId = null) => throw new NotSupportedException();
    public Task<ApiResponse<CashAdvance>> RepayAsync(string id, RepayAdvanceRequest request) => throw new NotSupportedException();
}

internal sealed class FakeParties : IPartyService
{
    public Task<PagedResponse<Party>> GetAllAsync(int page = 1, int pageSize = 50, string? search = null, string? type = null) =>
        Task.FromResult(new PagedResponse<Party> { Items = new List<Party> { new() { Id = "p1", Name = "Shree Traders", Mobile = "9000000000" } } });
    public Task<Party?> GetByIdAsync(string id) => throw new NotSupportedException();
    public Task<ApiResponse<Party>> CreateAsync(Party party) => throw new NotSupportedException();
    public Task<ApiResponse<Party>> UpdateAsync(Party party) => throw new NotSupportedException();
    public Task<ApiResponse<bool>> DeleteAsync(string id) => throw new NotSupportedException();
}

internal sealed class FakeExporter : ITabularExportService
{
    public List<(IExportableList Source, ExportFileType Type)> Exports { get; } = new();

    public Task<ExportOutcome> ExportAsync(IExportableList source, ExportFileType type,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default)
    {
        Exports.Add((source, type));
        return Task.FromResult(default(ExportOutcome)!);
    }
}
