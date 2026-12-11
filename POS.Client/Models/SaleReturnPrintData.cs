using POS.Client.Helpers;

namespace POS.Client.Models;

// A4 credit-note print payload for a sale return.
public class SaleReturnPrintData
{
    public string FirmName    { get; set; } = "Perfect Wholesaler";
    public string FirmAddress { get; set; } = PrintBranding.BusinessAddress;
    public string FirmPhone   { get; set; } = PrintBranding.BusinessPhone;
    public string FirmGstin   { get; set; } = PrintBranding.BusinessGstin;
    public string FirmEmail   { get; set; } = PrintBranding.BusinessEmail;
    /// <summary>Server id of the saved return; empty = no balance lookup.</summary>
    public string DocumentId  { get; set; } = string.Empty;
    /// <summary>Bill-level discount taken off the returned value.</summary>
    public decimal BillDiscount { get; set; }
    /// <summary>Money actually refunded / collected now; null = the settlement amount.</summary>
    public decimal? MoneyMoved { get; set; }

    public string   ReturnNo   { get; set; } = string.Empty;
    public DateTime ReturnDate { get; set; } = DateTime.Now;
    public string   OriginalBillNo   { get; set; } = string.Empty;
    public string   OriginalBillDate { get; set; } = string.Empty;
    public decimal  OriginalBillTotal { get; set; }
    public string   ReturnMode { get; set; } = string.Empty;
    public string   ReasonCode { get; set; } = string.Empty;
    public string   Reason     { get; set; } = string.Empty;
    public string   StoreName  { get; set; } = string.Empty;
    public string   Disposition { get; set; } = string.Empty;

    public string CustomerName    { get; set; } = string.Empty;
    public string CustomerMobile  { get; set; } = string.Empty;
    public string CustomerGstin   { get; set; } = string.Empty;

    public string SettlementType      { get; set; } = string.Empty;
    public string SettlementDirection { get; set; } = string.Empty;
    /// <summary>Formatted per-tender settlement lines, e.g. "Cash Rs. 200 → HDFC Drawer".</summary>
    public List<string> SettlementBreakdown { get; set; } = new();

    public string DispositionLabel => Disposition switch
    {
        "restock"         => "Restocked to store",
        "damage_stock"    => "Moved to Dead Stock (damaged)",
        "dead_stock"      => "Moved to Dead Stock (obsolete)",
        "supplier_return" => "Held for supplier return",
        _                 => Disposition,
    };

    /// <summary>Every line of the original sale bill (context for the return).</summary>
    public List<SaleReturnPrintRow> OriginalItems { get; set; } = new();
    public List<SaleReturnPrintRow> Items         { get; set; } = new();
    public List<SaleReturnPrintRow> ExchangeItems { get; set; } = new();
    public bool HasExchange => ExchangeItems.Count > 0;
    public bool HasOriginal => OriginalItems.Count > 0;

    public decimal ReturnTotal     { get; set; }
    public decimal ExchangeTotal   { get; set; }
    public decimal PriceDifference { get; set; }
    public decimal SettlementAmount { get; set; }
    public decimal TotalQty        { get; set; }

    public string SettlementLine =>
        SettlementDirection == "collect_from_customer" ? $"Collect from customer: Rs. {SettlementAmount:N2}"
        : SettlementDirection == "refund_to_customer"  ? $"Refund to customer: Rs. {SettlementAmount:N2}"
        : "No settlement (even exchange)";

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public string SignatureUrl { get; set; } = string.Empty;
    public bool   HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public string AmountInWords => AmountToWords.Convert(SettlementAmount > 0 ? SettlementAmount : ReturnTotal);
}

public class SaleReturnPrintRow
{
    public string Unit { get; set; } = string.Empty;
    /// <summary>Value before GST and its GST; null when the return carries no GST breakup.</summary>
    public decimal? Taxable { get; set; }
    public decimal Gst { get; set; }
    public decimal GstPercent { get; set; }
    public int     No          { get; set; }
    public string  ProductName { get; set; } = string.Empty;
    public decimal Qty         { get; set; }
    public decimal Rate        { get; set; }
    public decimal Amount      { get; set; }
}
