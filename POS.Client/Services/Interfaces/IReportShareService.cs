using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Reports ▸ "Send on WhatsApp": recipient picker + share request.</summary>
public interface IReportShareService
{
    Task<List<ShareRecipientOption>> GetRecipientsAsync(string reportType, string? storeId);

    Task<ReportShareResult> ShareAsync(ReportShareRequest request, string? financialYearId);
}
