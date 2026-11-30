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
