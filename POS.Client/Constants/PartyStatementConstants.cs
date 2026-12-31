namespace POS.Client.Constants;

/// <summary>
/// Constants for the Party Statement screen. Values mirror the server's
/// <c>ledger-statement.constants.ts</c> (row types, WhatsApp status) so the desktop can
/// interpret the <c>/ledger/parties/:partyId/statement*</c> responses.
/// </summary>
public static class PartyStatementConstants
{
    // ── Party kinds (picker) ────────────────────────────────────
    public const string KindCustomer = "customer";
    public const string KindSupplier = "supplier";

    // ── Statement row types ─────────────────────────────────────
    public const string RowOpening = "opening";
    public const string RowInvoice = "invoice";
    public const string RowPayment = "payment";
    public const string RowReturn  = "return";
    public const string RowAdvance = "advance";

    // ── WhatsApp send outcomes ──────────────────────────────────
    public const string WhatsAppSent   = "sent";
    public const string WhatsAppDryRun = "dry_run";
    public const string WhatsAppSkipped = "skipped";
    public const string WhatsAppFailed = "failed";

    // ── Paths / formats ─────────────────────────────────────────
    public const string BasePath = "ledger/parties";
    public const string ApiDateFormat = "yyyy-MM-dd";
    public const string PdfFilter = "PDF document (*.pdf)|*.pdf";
    public const string PdfExtension = "pdf";
    public const string FileSlug = "Party-Statement";
    public const string DisplayDateFormat = "dd-MMM-yyyy";

    // ── Account list (GET /ledger/accounts) ─────────────────────
    public const string AccountsPath = "ledger/accounts";
    public const string LedgerSegment = "ledger";
    public const string FilterAll = "all";
    public const string FilterDue = "due";
    public const string FilterAdvance = "advance";
    public const string SortName = "name";
    public const string SortBalance = "balance";
    public const string SortRecent = "recent";
    public const int AccountPageSize = 100;

    // ── Period chips ────────────────────────────────────────────
    public const string PeriodThisMonth = "month";
    public const string PeriodLastMonth = "lastMonth";
    public const string PeriodFinancialYear = "fy";
    public const string PeriodAll = "all";
    /// <summary>"All" starts before the first day the software could hold anything.</summary>
    public static readonly DateTime AllFrom = new(2000, 1, 1);

    // ── Ledger voucher types and their source documents ─────────
    public const string VchSales = "Sales";
    public const string VchPurchase = "Purchase";
    public const string VchReceipt = "Receipt";
    public const string VchPayment = "Payment";
    public const string VchCreditNote = "Credit Note";
    public const string VchDebitNote = "Debit Note";
    public const string VchAdvance = "Advance";

    public const string SourceSale = "sale";
    public const string SourcePurchase = "purchase";
    public const string SourceSaleReturn = "sale_return";
    public const string SourcePurchaseReturn = "purchase_return";

    // ── Search ──────────────────────────────────────────────────
    public const int PartySearchPageSize = 50;

    /// <summary>Human label for a server row type.</summary>
    public static string RowTypeLabel(string? type) => type switch
    {
        RowOpening => "Opening",
        RowInvoice => "Invoice",
        RowPayment => "Payment",
        RowReturn  => "Return",
        RowAdvance => "Advance",
        _ => string.IsNullOrWhiteSpace(type) ? string.Empty : type!,
    };
}
