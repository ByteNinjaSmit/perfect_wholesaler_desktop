using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Non-sale revenue (rent, commission, interest …) posted into Cash &amp; Bank.</summary>
public interface IOtherIncomeService
{
    Task<PagedResponse<OtherIncomeEntry>> ListAsync(string? storeId, string? source, int page, int limit);
    Task<OtherIncomeStats?> GetStatsAsync(string? storeId);
    Task<OtherIncomeEntry?> CreateAsync(CreateOtherIncomeRequest request);
}

/// <summary>Write-offs (damaged / expired / missing / theft / personal use).</summary>
public interface IInventoryLossService
{
    Task<PagedResponse<InventoryLossEntry>> ListAsync(string? storeId, string? lossType, int page, int limit);
    Task<InventoryLossStats?> GetStatsAsync(string? storeId);
    Task<InventoryLossEntry?> CreateAsync(CreateInventoryLossRequest request);
}

/// <summary>Physical stock counts reconciled against system stock.</summary>
public interface IStockAuditService
{
    Task<PagedResponse<StockAudit>> ListAsync(string? storeId, string? warehouseId, int page, int limit);
    Task<StockAudit?> GetByIdAsync(string id);
    Task<List<StockAuditSnapshotRow>> GetSnapshotAsync(string? storeId, string? warehouseId, string? search);
    Task<StockAudit?> CreateAsync(CreateStockAuditRequest request);
}

/// <summary>Store → warehouse stock requests.</summary>
public interface IBranchRequestService
{
    Task<PagedResponse<BranchRequest>> ListAsync(string? storeId, string? status, int page, int limit);
    Task<BranchRequest?> GetByIdAsync(string id);
    Task<BranchRequest?> CreateAsync(CreateBranchRequestRequest request);
    Task<BranchRequest?> ApproveAsync(string id, ApproveBranchRequestRequest request);
    Task<BranchRequest?> RejectAsync(string id, string reason);
    Task<BranchRequest?> FulfilAsync(string id, FulfilBranchRequestRequest request);
    Task<BranchRequest?> CancelAsync(string id);
}

/// <summary>Sale refund without a bill: item + qty + price, paid out of Cash &amp; Bank (/returns/refunds).</summary>
public interface ISaleRefundService
{
    Task<PagedResponse<SaleRefundRecord>> ListAsync(string? storeId, string? startDate, string? endDate, int page, int limit);
    Task<SaleRefundRecord?> CreateAsync(CreateSaleRefundRequest request);

    /// <summary>Sale Refund report page: shared report filters (dates, search, store / warehouse scope).</summary>
    Task<PagedResponse<SaleRefundRecord>> ListReportAsync(ReportQuery query);
    Task<SaleRefundSummary?> GetSummaryAsync(ReportQuery query);

    /// <summary>One refund with the account names and the user who made it (GET returns/refunds/:id).</summary>
    Task<SaleRefundRecord?> GetByIdAsync(string id);
}
