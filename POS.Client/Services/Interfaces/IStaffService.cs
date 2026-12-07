using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Staff master, attendance and salary operations (modules/staff).</summary>
public interface IStaffService
{
    // ── Master ──────────────────────────────────────────────────────
    Task<PagedResponse<Staff>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? search = null, string? role = null, string? status = null, string? storeId = null,
        bool includePayroll = false);
    Task<ApiResponse<Staff>> CreateAsync(StaffSaveRequest request);
    Task<ApiResponse<Staff>> UpdateAsync(string id, StaffSaveRequest request);
    /// <summary>Marks a staff member as left; returns the final salary cycle that is now due.</summary>
    Task<ApiResponse<DeactivateStaffResult>> DeactivateAsync(string id, DeactivateStaffRequest request);
    Task<ApiResponse<Staff>> ReactivateAsync(string id, ReactivateStaffRequest request);

    // ── Attendance ──────────────────────────────────────────────────
    Task<PagedResponse<StaffAttendance>> GetAttendanceAsync(int page = 1, int pageSize = 50,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null);
    Task<ApiResponse<StaffAttendance>> MarkAttendanceAsync(MarkAttendanceRequest request);
    Task<ApiResponse<StaffAttendance>> CheckOutAsync(CheckOutRequest request);
    /// <summary>Today's board. <paramref name="storeId"/>: null = every store, "null" = central.</summary>
    Task<ApiResponse<AttendanceTodayBoard>> GetAttendanceTodayAsync(string? storeId = null);

    // ── Salary ──────────────────────────────────────────────────────
    Task<PagedResponse<StaffSalary>> GetSalariesAsync(int page = 1, int pageSize = 30,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null);
    /// <summary>Single salary with full staff details populated (for the salary slip).</summary>
    Task<StaffSalary?> GetSalaryByIdAsync(string id);
    /// <summary>Dry-run salary (attendance up to today, advances, net) — nothing is saved.</summary>
    Task<ApiResponse<SalaryPreview>> PreviewSalaryAsync(GenerateSalaryRequest request);
    Task<ApiResponse<StaffSalary>> GenerateSalaryAsync(GenerateSalaryRequest request);
    Task<ApiResponse<PayrollBatchResult>> GeneratePayrollBatchAsync(GeneratePayrollBatchRequest request);
    Task<ApiResponse<StaffSalary>> PaySalaryAsync(string id, PaySalaryRequest request);
    Task<ApiResponse<StaffSalary>> SetSalaryLockAsync(string id, bool lockIt);
    /// <summary>Monthly payroll board (month = yyyy-MM, the month the cycles end in).</summary>
    Task<ApiResponse<SalaryBoard>> GetSalaryBoardAsync(string month, string? storeId = null);
    Task<ApiResponse<StaffSalary>> RegenerateSalaryAsync(string id, RegenerateSalaryRequest request);
    Task<ApiResponse<StaffSalary>> CancelSalaryAsync(string id, string reason);
}
