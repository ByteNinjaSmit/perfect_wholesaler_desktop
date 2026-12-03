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

    // ── Attendance ──────────────────────────────────────────────────
    Task<PagedResponse<StaffAttendance>> GetAttendanceAsync(int page = 1, int pageSize = 50,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null);
    Task<ApiResponse<StaffAttendance>> MarkAttendanceAsync(MarkAttendanceRequest request);
    Task<ApiResponse<StaffAttendance>> CheckOutAsync(CheckOutRequest request);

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
}
