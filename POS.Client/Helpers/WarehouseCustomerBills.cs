using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Pure rules behind "Receive payment" on the Customer Accounts tab: which bills belong to a customer group and
/// which unpaid bill is settled first (the oldest). A group key is the customer's mobile, or the customer id when
/// the bills carry no mobile (then the name is the only link left).
/// </summary>
public static class WarehouseCustomerBills
{
    /// <summary>True when <paramref name="groupKey"/> is a mobile number (digits only, long enough).</summary>
    public static bool IsMobileKey(string? groupKey) =>
        !string.IsNullOrWhiteSpace(groupKey)
        && groupKey.Trim().Length >= WarehouseReportConstants.MobileKeyMinDigits
        && groupKey.Trim().All(char.IsDigit);

    /// <summary>The text to send as the report <c>search</c> to find a group's bills: the mobile, else the name.</summary>
    public static string SearchTerm(WarehouseCustomerAccount group) =>
        IsMobileKey(group.GroupId) ? group.GroupId.Trim() : group.DisplayName.Trim();

    /// <summary>True when <paramref name="bill"/> was raised for the customer of <paramref name="group"/>.</summary>
    public static bool Matches(SaleInvoice bill, WarehouseCustomerAccount group)
    {
        if (IsMobileKey(group.GroupId))
            return Digits(bill.CustomerMobile) == Digits(group.GroupId);
        return !string.IsNullOrWhiteSpace(group.DisplayName)
               && string.Equals(bill.CustomerEnglishName?.Trim(), group.DisplayName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The group's oldest confirmed invoice that still owes money; null when everything is paid.</summary>
    public static SaleInvoice? OldestUnpaid(IEnumerable<SaleInvoice> bills, WarehouseCustomerAccount group) =>
        bills.Where(b => b.IsPaymentPending && Matches(b, group))
             .OrderBy(b => b.BillDate)
             .FirstOrDefault();

    /// <summary>
    /// Walks EVERY page of the customer's pending bills (the list is newest-first, so the oldest bill can sit on any
    /// page) and returns the oldest one that still owes money. The page count comes from the server's own total.
    /// </summary>
    public static async Task<SaleInvoice?> FindOldestUnpaidAsync(
        Func<int, Task<PagedResponse<SaleInvoice>>> fetchPage, WarehouseCustomerAccount group)
    {
        SaleInvoice? oldest = null;
        for (var page = 1; page <= WarehouseReportConstants.CustomerBillLookupMaxPages; page++)
        {
            var result = await fetchPage(page);
            var candidate = OldestUnpaid(result.Items, group);
            if (candidate != null && (oldest == null || candidate.BillDate < oldest.BillDate)) oldest = candidate;
            if (result.Items.Count == 0 || page >= result.TotalPages) break;
        }
        return oldest;
    }

    private static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsDigit).ToArray());
}
