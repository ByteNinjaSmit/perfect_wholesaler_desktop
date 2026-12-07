using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffService : IStaffService
{
    private readonly HttpClient _http;

    // Optional/nullable props serialize to `undefined` (server zod rejects null).
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public StaffService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    // ── Master ──────────────────────────────────────────────────────
    public async Task<PagedResponse<Staff>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? search = null, string? role = null, string? status = null, string? storeId = null,
        bool includePayroll = false)
    {
        var url = HttpQuery.Build("staff", new()
        {
            ["page"] = page, ["limit"] = pageSize,
            ["search"] = search, ["role"] = role, ["status"] = status, ["storeId"] = storeId,
            ["include"] = includePayroll ? "payroll" : null,
        });
        return await GetPagedAsync<Staff>(url);
    }

    public Task<ApiResponse<Staff>> CreateAsync(StaffSaveRequest request) =>
        PostAsync<Staff>("staff", request);

    public async Task<ApiResponse<Staff>> UpdateAsync(string id, StaffSaveRequest request)
    {
        var resp = await _http.PatchAsJsonAsync($"staff/{id}", request, WriteOpts);
        return await ReadAsync<Staff>(resp);
    }

    public Task<ApiResponse<DeactivateStaffResult>> DeactivateAsync(string id, DeactivateStaffRequest request) =>
        PostAsync<DeactivateStaffResult>($"staff/{id}/deactivate", request);

    public Task<ApiResponse<Staff>> ReactivateAsync(string id, ReactivateStaffRequest request) =>
        PostAsync<Staff>($"staff/{id}/reactivate", request);

    // ── Attendance ──────────────────────────────────────────────────
    public async Task<PagedResponse<StaffAttendance>> GetAttendanceAsync(int page = 1, int pageSize = 50,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null)
    {
        var url = HttpQuery.Build("staff/attendance/list", new()
        {
            ["page"] = page, ["limit"] = pageSize,
            ["staffId"] = staffId, ["status"] = status,
            ["startDate"] = startDate, ["endDate"] = endDate, ["storeId"] = storeId,
        });
        return await GetPagedAsync<StaffAttendance>(url);
    }

    public Task<ApiResponse<StaffAttendance>> MarkAttendanceAsync(MarkAttendanceRequest request) =>
        PostAsync<StaffAttendance>("staff/attendance", request);

    public Task<ApiResponse<StaffAttendance>> CheckOutAsync(CheckOutRequest request) =>
        PostAsync<StaffAttendance>("staff/attendance/check-out", request);

    public Task<ApiResponse<AttendanceTodayBoard>> GetAttendanceTodayAsync(string? storeId = null) =>
        GetAsync<AttendanceTodayBoard>(HttpQuery.Build("staff/attendance/today", new() { ["storeId"] = storeId }));

    // ── Salary ──────────────────────────────────────────────────────
    public async Task<PagedResponse<StaffSalary>> GetSalariesAsync(int page = 1, int pageSize = 30,
        string? staffId = null, string? status = null, string? startDate = null, string? endDate = null, string? storeId = null)
    {
        var url = HttpQuery.Build("staff/salary/list", new()
        {
            ["page"] = page, ["limit"] = pageSize,
            ["staffId"] = staffId, ["status"] = status,
            ["startDate"] = startDate, ["endDate"] = endDate, ["storeId"] = storeId,
        });
        return await GetPagedAsync<StaffSalary>(url);
    }

    public async Task<StaffSalary?> GetSalaryByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<StaffSalary>>($"staff/salary/{id}");
        return resp?.Data;
    }

    public Task<ApiResponse<SalaryPreview>> PreviewSalaryAsync(GenerateSalaryRequest request) =>
        PostAsync<SalaryPreview>("staff/salary/preview", request);

    public Task<ApiResponse<StaffSalary>> GenerateSalaryAsync(GenerateSalaryRequest request) =>
        PostAsync<StaffSalary>("staff/salary/generate", request);

    public Task<ApiResponse<PayrollBatchResult>> GeneratePayrollBatchAsync(GeneratePayrollBatchRequest request) =>
        PostAsync<PayrollBatchResult>("staff/salary/generate-batch", request);

    public Task<ApiResponse<StaffSalary>> PaySalaryAsync(string id, PaySalaryRequest request) =>
        PostAsync<StaffSalary>($"staff/salary/{id}/pay", request);

    public Task<ApiResponse<StaffSalary>> SetSalaryLockAsync(string id, bool lockIt) =>
        PostAsync<StaffSalary>($"staff/salary/{id}/lock", new LockSalaryRequest { Lock = lockIt });

    public Task<ApiResponse<SalaryBoard>> GetSalaryBoardAsync(string month, string? storeId = null) =>
        GetAsync<SalaryBoard>(HttpQuery.Build("staff/salary/board", new() { ["month"] = month, ["storeId"] = storeId }));

    public Task<ApiResponse<StaffSalary>> RegenerateSalaryAsync(string id, RegenerateSalaryRequest request) =>
        PostAsync<StaffSalary>($"staff/salary/{id}/regenerate", request);

    public Task<ApiResponse<StaffSalary>> CancelSalaryAsync(string id, string reason) =>
        PostAsync<StaffSalary>($"staff/salary/{id}/cancel", new CancelSalaryRequest { Reason = reason });

    // ── Shared HTTP plumbing ────────────────────────────────────────
    private async Task<PagedResponse<T>> GetPagedAsync<T>(string url)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<T>>(url);
        if (resp == null) return new PagedResponse<T>();
        return new PagedResponse<T>
        {
            Items = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page = resp.Pagination.Page,
            PageSize = resp.Pagination.Limit == 0 ? 1 : resp.Pagination.Limit,
        };
    }

    // Reads the envelope on errors too, so the server's message and code reach the screen.
    private async Task<ApiResponse<T>> GetAsync<T>(string url) => await ReadAsync<T>(await _http.GetAsync(url));

    private async Task<ApiResponse<T>> PostAsync<T>(string url, object body)
    {
        var resp = await _http.PostAsJsonAsync(url, body, WriteOpts);
        return await ReadAsync<T>(resp);
    }

    private static async Task<ApiResponse<T>> ReadAsync<T>(HttpResponseMessage resp)
    {
        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        if (result == null) return new ApiResponse<T> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)resp.StatusCode;
        return result;
    }
}
