using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Which Warehouse Sale List row actions are allowed for a bill. Pure functions (no UI, no services) so the
/// enabled-state of the WhatsApp and Cancel buttons is unit-testable; the server re-checks every rule.
/// </summary>
public static class WarehouseBillRules
{
    private const string ConfirmedStatus = "confirmed";
    private const string InvoiceBillType = "invoice";
    private const string UnpaidStatus = "unpaid";
    private const decimal MoneyEpsilon = 0.01m;

    /// <summary>A confirmed invoice with a valid customer mobile, for a user holding UPDATE on the module.</summary>
    public static bool CanSendWhatsApp(SaleInvoice? bill, bool canUpdate) =>
        canUpdate
        && bill != null
        && Is(bill.Status, ConfirmedStatus)
        && Is(bill.BillType, InvoiceBillType)
        && IndianFormats.IsValidRequiredMobile(bill.CustomerMobile);

    /// <summary>
    /// Cancel is for a bill nothing has been paid on: a cancelled bill is already gone, and a paid / partly paid
    /// bill (the server rejects it) must be reversed with a sale return instead.
    /// </summary>
    public static bool CanCancel(SaleInvoice? bill, bool canDelete) =>
        canDelete
        && bill != null
        && Is(bill.Status, ConfirmedStatus)
        && !HasPayment(bill);

    /// <summary>True when money has been received (paid or partially paid), so the bill needs a return, not a cancel.</summary>
    public static bool HasPayment(SaleInvoice bill) =>
        !Is(bill.PaymentStatus, UnpaidStatus) || bill.PaidAmount > MoneyEpsilon;

    private static bool Is(string? value, string expected) =>
        string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
}
