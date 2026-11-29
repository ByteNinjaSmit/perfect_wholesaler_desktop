using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>WhatsApp payment reminders for customers who owe money (/payment-reminders).</summary>
public interface IPaymentReminderService
{
    /// <summary>Customers with balance &gt; 0, optionally filtered by minimum amount / days since last entry.</summary>
    Task<List<OverdueCustomer>> GetOverdueAsync(decimal? minAmount = null, int? minDays = null);

    Task<SendReminderResult> SendAsync(string partyId);

    Task<SendBulkRemindersResult> SendBulkAsync(SendBulkRemindersRequest request);

    Task<PaymentReminderHistoryPage> GetHistoryAsync(string? partyId = null, int page = 1, int limit = 30);
}
