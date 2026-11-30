using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Client for GET /reports/gst/reconciliation (outward vs inward GST + data-quality anomalies).
/// The chosen financial year travels as the X-Financial-Year-Id header; store scope is
/// enforced server-side from the token.
/// </summary>
public interface IGstReconciliationService
{
    /// <exception cref="InvalidOperationException">Carries the server message when the request fails.</exception>
    Task<GstReconciliationReport> GetReconciliationAsync(ReportQuery query);
}
