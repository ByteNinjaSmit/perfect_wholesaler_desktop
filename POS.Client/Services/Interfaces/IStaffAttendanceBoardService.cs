using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Whole-team attendance: one day, bulk marks and the month register. A failed call throws.</summary>
public interface IStaffAttendanceBoardService
{
    Task<AttendanceTodayBoard> GetDayAsync(DateTime date, string? storeId = null);
    Task<AttendanceBulkResult> MarkBulkAsync(AttendanceBulkRequest request);
    Task<AttendanceBulkResult> CheckOutAllAsync(string? storeId = null);
    Task<AttendanceRegister> GetRegisterAsync(DateTime month, string? storeId = null);
}
