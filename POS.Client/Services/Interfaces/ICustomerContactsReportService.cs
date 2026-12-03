using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only Customer Contacts report client. The chosen financial year travels as the
/// X-Financial-Year-Id header; store scope is also enforced server-side from the token.
/// </summary>
public interface ICustomerContactsReportService
{
    /// <summary>One page of distinct customer mobiles for the date range / scope / search.</summary>
    Task<CustomerContactsResult> GetContactsAsync(ReportQuery query);
}
