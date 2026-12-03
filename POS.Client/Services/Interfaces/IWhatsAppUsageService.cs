using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only client for the outbound WhatsApp usage + spend report. The chosen
/// financial year travels as the X-Financial-Year-Id header; store scope is
/// enforced server-side from the token.
/// </summary>
public interface IWhatsAppUsageService
{
    /// <summary>Template catalogue + day-wise / per-template tallies + derived cost for the scope/range.</summary>
    Task<WhatsAppUsageSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>One page of the unified message list (every ERP template), newest first.</summary>
    Task<PagedResponse<WhatsAppMessageRow>> GetMessagesAsync(ReportQuery query, WhatsAppMessageFilter filter);
}
