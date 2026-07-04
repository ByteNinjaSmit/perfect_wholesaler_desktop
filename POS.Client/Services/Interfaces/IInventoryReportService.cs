using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Fetches the scoped inventory / stock report from /reports/inventory/*.</summary>
public interface IInventoryReportService
{
    Task<InventorySummary> GetSummaryAsync(ReportQuery query);
    Task<List<InventoryProductRow>> GetByProductAsync(ReportQuery query);
}
