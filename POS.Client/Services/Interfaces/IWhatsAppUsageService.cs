using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only client for the outbound WhatsApp usage + spend report. The chosen
/// financial year travels as the X-Financial-Year-Id header; store scope is
/// enforced server-side from the token.
/// </summary>
public interface IWhatsAppUsageService
{
    /// <summary>Template catalogue + delivery-status counts + derived spend for the scope/range.</summary>
    Task<WhatsAppUsageSummary> GetSummaryAsync(ReportQuery query);
}
