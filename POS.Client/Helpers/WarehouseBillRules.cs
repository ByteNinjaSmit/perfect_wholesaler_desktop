using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Which Warehouse Sale List row actions are allowed for a bill. Pure functions (no UI, no services) so the
/// enabled-state of the WhatsApp button is unit-testable; the server re-checks every rule.
/// </summary>
public static class WarehouseBillRules
{
    private const string ConfirmedStatus = "confirmed";
    private const string InvoiceBillType = "invoice";

    /// <summary>A confirmed invoice with a valid customer mobile, for a user holding UPDATE on the module.</summary>
    public static bool CanSendWhatsApp(SaleInvoice? bill, bool canUpdate) =>
        canUpdate
        && bill != null
        && Is(bill.Status, ConfirmedStatus)
        && Is(bill.BillType, InvoiceBillType)
        && IndianFormats.IsValidRequiredMobile(bill.CustomerMobile);

    private static bool Is(string? value, string expected) =>
        string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
}
