using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class SalesPrintData
{
    public string   FirmName      { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress   { get; set; } = PrintBranding.BusinessAddress;
    public string   FirmPhone     { get; set; } = PrintBranding.BusinessPhone;
    public string   FirmGstin     { get; set; } = PrintBranding.BusinessGstin;
    public string   FirmEmail     { get; set; } = PrintBranding.BusinessEmail;
    /// <summary>Server id of the saved document; empty (previews, test prints) = no balance lookup.</summary>
    public string   DocumentId    { get; set; } = string.Empty;
    public string   Salesperson   { get; set; } = string.Empty;
    public string   PoNumber      { get; set; } = string.Empty;
    /// <summary>Bill-level discount for the A4 bill; null = <c>TotalDiscount</c>.</summary>
    public decimal? BillDiscount  { get; set; }
    /// <summary>Money received when the bill was made (A4 "Paid"); null = <c>ReceivedAmount</c>.</summary>
    public decimal? PaidAtBilling { get; set; }

    public string   BillNo        { get; set; } = string.Empty;
    public DateTime BillDate      { get; set; } = DateTime.Now;
    public string   BillType      { get; set; } = string.Empty;

    public string   CustomerName    { get; set; } = string.Empty;
    public string   CustomerAddress { get; set; } = string.Empty;
    public string   CustomerMobile  { get; set; } = string.Empty;
    public string   CustomerGstin   { get; set; } = string.Empty;

    public List<SaleInvoiceItem> Items { get; set; } = new();

    public decimal TaxableAmount  { get; set; }
    public decimal Cgst           { get; set; }
    public decimal Sgst           { get; set; }

    /// <summary>Sum of line MRPs — only set when genuinely above the net total, so a
    /// bill with no MRP tracked renders with no MRP row at all.</summary>
    public decimal MrpTotal       { get; set; }
    /// <summary>MRP markdown already priced into each line's rate (MrpTotal minus the
    /// net total) — a separate step from <see cref="TotalDiscount"/> below.</summary>
    public decimal MrpDiscount    { get; set; }
    /// <summary>The bill-level discount actually subtracted from the net total — never
    /// the MRP markdown, which is shown as the MRP Total row + MrpDiscount instead.</summary>
    public decimal TotalDiscount  { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff       { get; set; }
    public decimal GrandTotal     { get; set; }
    public decimal ReceivedAmount  { get; set; }
    public decimal ReturnAmount    { get; set; }
    public decimal CashAmount      { get; set; }
    public decimal BankAmount      { get; set; }
    public string  Narration       { get; set; } = string.Empty;
    public int     PrintCount      { get; set; } = 1;

    /// <summary>"CUSTOMER COPY" / "OFFICE COPY" (see PrintCopyLabels); empty prints the plain bill.</summary>
    public string  CopyLabel       { get; set; } = string.Empty;

    /// <summary>Title line of the bill: "TAX INVOICE", followed by the copy label when one is set.</summary>
    public string DocumentTitle => string.IsNullOrWhiteSpace(CopyLabel)
        ? PrintCopyLabels.TaxInvoiceTitle
        : $"{PrintCopyLabels.TaxInvoiceTitle} - {CopyLabel}";

    /// <summary>Dated payment trail (billing, credit left, later receipts) — empty for plain paid bills.</summary>
    public List<POS.Client.Helpers.PaymentHistoryEntry> PaymentHistory { get; set; } = new();
    public bool HasPaymentHistory => PaymentHistory.Count > 0;
    /// <summary>Still owed on this bill when printed (0 once settled).</summary>
    public decimal BalanceDue { get; set; }

    /// <summary>Franchise bills: dated payment legs + Total / Paid / Due + tender summary; null / no legs hides the printed block.</summary>
    public PaymentHistorySummary? Payments { get; set; }
    public bool HasPayments => Payments is { HasLegs: true };

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public decimal TotalQty        => Items.Sum(i => i.Qty);

    public string  SignatureUrl    { get; set; } = string.Empty;
    public bool    HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    /// <summary>
    /// Receipt "Type" line: the real tender mix (e.g. "Cash + Credit", "Cash + UPI") derived from
    /// the amounts, not the single bill-type combo the cashier had selected before splitting.
    /// </summary>
    public string TypeLabel
    {
        get
        {
            if (string.Equals(BillType, "estimate", StringComparison.OrdinalIgnoreCase)) return "Estimate";

            var cash = CashAmount;
            var bank = BankAmount;
            // Quick-pay UPI bills carry the whole receipt in CashAmount; route it to the bank leg.
            if (bank == 0m && string.Equals(BillType, "UPI", StringComparison.OrdinalIgnoreCase))
            {
                bank = cash;
                cash = 0m;
            }

            var parts = new List<string>();
            if (cash > 0m) parts.Add("Cash");
            if (bank > 0m) parts.Add("UPI");
            if (GrandTotal - (cash + bank) > 0.5m && ReturnAmount <= 0m) parts.Add("Credit");

            if (parts.Count > 0) return string.Join(" + ", parts);
            return string.IsNullOrWhiteSpace(BillType) || BillType.Equals("invoice", StringComparison.OrdinalIgnoreCase)
                ? "Cash"
                : BillType;
        }
    }

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}
