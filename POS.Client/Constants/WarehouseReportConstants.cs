namespace POS.Client.Constants;

/// <summary>Fixed texts and limits of the Warehouse Sale List report (Reports menu, central users only).</summary>
public static class WarehouseReportConstants
{
    public const string Title = "Warehouse Sale List";
    public const string DefaultWarehouseName = "Warehouse (Central)";
    public const string ScopeCaption = "Warehouse";

    public const string BillsTabHeader = "Bills";
    public const string CustomerAccountsTabHeader = "Customer Accounts";
    public const string CustomerColumnHeader = "Customer";

    public const string BillsExportTitle = "Warehouse Sales Report";
    public const string CustomerAccountsExportTitle = "Warehouse Customer Accounts";

    public const string ReceiveTitle = "Receive Warehouse Payment";
    public const string NoOutstandingMessage = "This bill has no outstanding balance.";
    public const string BillNotFoundMessage = "Warehouse sale not found.";
    public const string NoCustomerDueMessage = "This customer has no unpaid bill in the selected financial year.";
    public const string SelectBillMessage = "Select a bill first.";
    public const string SelectCustomerMessage = "Select a customer first.";
    public const string LoadingBill = "Loading bill…";
    public const string PreparingPrint = "Preparing print…";
    public const string FindingCustomerBills = "Finding unpaid bills…";
    public const string SendingWhatsApp = "Sending WhatsApp receipt…";
    public const string WhatsAppTitle = "WhatsApp Receipt";
    public static string WhatsAppConfirm(string billNo, string mobile) =>
        $"Send the receipt of bill {billNo} on WhatsApp to {mobile}?";

    public const string CancelTitle = "Cancel Warehouse Bill";
    public const string CancellingBill = "Cancelling bill…";
    public const string CancelNeedsReturnMessage =
        "This bill has a payment on it and cannot be cancelled. Use a Sale Return instead.";
    public static string CancelConfirm(string billNo) =>
        $"Cancel bill {billNo}? This reverses stock and ledger entries and cannot be undone.";
    public static string BillCancelled(string billNo) => $"Bill {billNo} cancelled.";
    public const string AccountsLoadFailedPrefix = "Customer accounts could not be loaded: ";

    public const string AccountsEmptyMessage = "No warehouse sales found for the selected filters.";
    public const string AccountsSelectHint = "Select a customer to see which accounts received their payments.";

    /// <summary>The server's payment-status filter values the report sends.</summary>
    public const string PendingPaymentStatus = "pending";
    public const string ConfirmedStatus = "confirmed";
    public const string InvoiceBillType = "invoice";

    /// <summary>Upper bound of the unpaid-bill lookup behind "Receive" on the Customer Accounts tab.</summary>
    public const int CustomerBillLookupLimit = 200;

    /// <summary>Safety cap on pages walked when looking for a customer's oldest unpaid bill (200 rows per page).</summary>
    public const int CustomerBillLookupMaxPages = 50;

    /// <summary>A customer key with at least this many digits (and nothing else) is a mobile number.</summary>
    public const int MobileKeyMinDigits = 10;
}
