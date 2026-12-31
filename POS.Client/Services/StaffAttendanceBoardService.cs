using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffAttendanceBoardService : IStaffAttendanceBoardService
{
    private readonly HttpClient _http;

    public StaffAttendanceBoardService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public Task<AttendanceTodayBoard> GetDayAsync(DateTime date, string? storeId = null) =>
        ApiReader.GetAsync<AttendanceTodayBoard>(_http, HttpQuery.Build(StaffAttendanceConstants.DayEndpoint,
            new() { ["date"] = AttendanceDayCodes.DayKey(date), ["storeId"] = storeId }));

    public async Task<AttendanceBulkResult> MarkBulkAsync(AttendanceBulkRequest request) =>
        await ApiReader.DataAsync<AttendanceBulkResult>(
            await _http.PostAsJsonAsync(StaffAttendanceConstants.BulkEndpoint, request));

    public async Task<AttendanceBulkResult> CheckOutAllAsync(string? storeId = null) =>
        await ApiReader.DataAsync<AttendanceBulkResult>(await _http.PostAsJsonAsync(
            StaffAttendanceConstants.CheckOutAllEndpoint, new CheckOutAllRequest { StoreId = storeId }));

    public Task<AttendanceRegister> GetRegisterAsync(DateTime month, string? storeId = null) =>
        ApiReader.GetAsync<AttendanceRegister>(_http, HttpQuery.Build(StaffAttendanceConstants.RegisterEndpoint,
            new() { ["month"] = StaffDates.MonthKey(month), ["storeId"] = storeId }));
}
