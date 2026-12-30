using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class OtherIncomeService : IOtherIncomeService
{
    private const string Path = "other-income";
    private readonly OpsApiClient _api;
    public OtherIncomeService(OpsApiClient api) => _api = api;

    public Task<PagedResponse<OtherIncomeEntry>> ListAsync(string? storeId, string? source, int page, int limit) =>
        _api.GetPagedAsync<OtherIncomeEntry>(Path,
            new Dictionary<string, object?> { ["storeId"] = storeId, ["source"] = source }, page, limit);

    public Task<OtherIncomeStats?> GetStatsAsync(string? storeId) =>
        _api.GetAsync<OtherIncomeStats>($"{Path}/stats", new Dictionary<string, object?> { ["storeId"] = storeId });

    public Task<OtherIncomeEntry?> CreateAsync(CreateOtherIncomeRequest request) =>
        _api.PostAsync<OtherIncomeEntry>(Path, request);
}

public class InventoryLossService : IInventoryLossService
{
    private const string Path = "inventory-loss";
    private readonly OpsApiClient _api;
    public InventoryLossService(OpsApiClient api) => _api = api;

    public Task<PagedResponse<InventoryLossEntry>> ListAsync(string? storeId, string? lossType, int page, int limit) =>
        _api.GetPagedAsync<InventoryLossEntry>(Path,
            new Dictionary<string, object?> { ["storeId"] = storeId, ["lossType"] = lossType }, page, limit);

    public Task<InventoryLossStats?> GetStatsAsync(string? storeId) =>
        _api.GetAsync<InventoryLossStats>($"{Path}/stats", new Dictionary<string, object?> { ["storeId"] = storeId });

    public Task<InventoryLossEntry?> CreateAsync(CreateInventoryLossRequest request) =>
        _api.PostAsync<InventoryLossEntry>(Path, request);
}

public class StockAuditService : IStockAuditService
{
    private const string Path = "stock-audits";
    private readonly OpsApiClient _api;
    public StockAuditService(OpsApiClient api) => _api = api;

    public Task<PagedResponse<StockAudit>> ListAsync(string? storeId, string? warehouseId, int page, int limit) =>
        _api.GetPagedAsync<StockAudit>(Path,
            new Dictionary<string, object?> { ["storeId"] = storeId, ["warehouseId"] = warehouseId }, page, limit);

    public Task<StockAudit?> GetByIdAsync(string id) =>
        _api.GetAsync<StockAudit>($"{Path}/{Uri.EscapeDataString(id)}");

    public async Task<List<StockAuditSnapshotRow>> GetSnapshotAsync(string? storeId, string? warehouseId, string? search) =>
        await _api.GetAsync<List<StockAuditSnapshotRow>>($"{Path}/snapshot",
            new Dictionary<string, object?> { ["storeId"] = storeId, ["warehouseId"] = warehouseId, ["search"] = search })
        ?? new List<StockAuditSnapshotRow>();

    public Task<StockAudit?> CreateAsync(CreateStockAuditRequest request) =>
        _api.PostAsync<StockAudit>(Path, request);
}

public class BranchRequestService : IBranchRequestService
{
    private const string Path = "branch-requests";
    private readonly OpsApiClient _api;
    public BranchRequestService(OpsApiClient api) => _api = api;

    private static string Item(string id, string? action = null) =>
        action == null ? $"{Path}/{Uri.EscapeDataString(id)}" : $"{Path}/{Uri.EscapeDataString(id)}/{action}";

    public Task<PagedResponse<BranchRequest>> ListAsync(string? storeId, string? status, int page, int limit) =>
        _api.GetPagedAsync<BranchRequest>(Path,
            new Dictionary<string, object?> { ["storeId"] = storeId, ["status"] = status }, page, limit);

    public Task<BranchRequest?> GetByIdAsync(string id) => _api.GetAsync<BranchRequest>(Item(id));
    public Task<BranchRequest?> CreateAsync(CreateBranchRequestRequest request) => _api.PostAsync<BranchRequest>(Path, request);
    public Task<BranchRequest?> ApproveAsync(string id, ApproveBranchRequestRequest request) => _api.PatchAsync<BranchRequest>(Item(id, "approve"), request);
    public Task<BranchRequest?> RejectAsync(string id, string reason) =>
        _api.PatchAsync<BranchRequest>(Item(id, "reject"), new DecisionNoteRequest { DecisionNote = reason });
    public Task<BranchRequest?> FulfilAsync(string id, FulfilBranchRequestRequest request) => _api.PatchAsync<BranchRequest>(Item(id, "fulfil"), request);
    public Task<BranchRequest?> CancelAsync(string id) => _api.PatchAsync<BranchRequest>(Item(id, "cancel"));
}

public class SaleRefundService : ISaleRefundService
{
    private const string Path = "returns/refunds";
    private readonly OpsApiClient _api;
    public SaleRefundService(OpsApiClient api) => _api = api;

    public Task<PagedResponse<SaleRefundRecord>> ListAsync(string? storeId, string? startDate, string? endDate, int page, int limit) =>
        _api.GetPagedAsync<SaleRefundRecord>(Path,
            new Dictionary<string, object?> { ["storeId"] = storeId, ["startDate"] = startDate, ["endDate"] = endDate }, page, limit);

    public Task<SaleRefundRecord?> CreateAsync(CreateSaleRefundRequest request) =>
        _api.PostAsync<SaleRefundRecord>(Path, request);

    public Task<PagedResponse<SaleRefundRecord>> ListReportAsync(ReportQuery query) =>
        _api.GetPagedAsync<SaleRefundRecord>(Path, ReportFilters(query), query.Page, query.PageSize);

    public Task<SaleRefundSummary?> GetSummaryAsync(ReportQuery query) =>
        _api.GetAsync<SaleRefundSummary>($"{Path}/summary", ReportFilters(query));

    public Task<SaleRefundRecord?> GetByIdAsync(string id) =>
        _api.GetAsync<SaleRefundRecord>($"{Path}/{Uri.EscapeDataString(id)}");

    // Dates are whole IST business days (the server stores instants); company / individual-store
    // scopes need no extra flag - the store id (or its absence) already says it.
    private static Dictionary<string, object?> ReportFilters(ReportQuery q) => new()
    {
        ["storeId"] = string.IsNullOrEmpty(q.StoreId) ? null : q.StoreId,
        ["scope"] = q.Scope is ReportScopes.Warehouse or ReportScopes.AllStores ? q.Scope : null,
        ["search"] = string.IsNullOrWhiteSpace(q.Search) ? null : q.Search.Trim(),
        ["startDate"] = q.From.HasValue ? $"{q.From.Value:yyyy-MM-dd}T00:00:00+05:30" : null,
        ["endDate"] = q.To.HasValue ? $"{q.To.Value:yyyy-MM-dd}T23:59:59.999+05:30" : null,
    };
}
