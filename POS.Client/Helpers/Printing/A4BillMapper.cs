using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Models.Printing;

namespace POS.Client.Helpers.Printing;

/// <summary>Maps each document's print data onto the one shared A4 bill layout.</summary>
public static class A4BillMapper
{
    private const string Estimate = "Estimate";
    private const string Within = "Within State";
    private const string CollectDirection = "collect_from_customer";
    private const string NoDirection = "none";
    private const string PurchaseReplacement = "replacement";
    private static readonly string[] PurchaseCashRefunds = { "cash_refund", "bank_refund" };

    public static A4BillModel FromSale(SalesPrintData d, string documentKey)
    {
        var estimate = string.Equals(d.BillType, Estimate, StringComparison.OrdinalIgnoreCase);
        var rows = d.Items.Select((i, n) => Row(n, i.ProductName, i.Qty, i.FreeQty, i.Unit, i.TaxableRate, i.TotalTaxable, i.TotalAmount)).ToList();

        decimal cgst = d.Cgst, sgst = d.Sgst;
        if (cgst == 0 && sgst == 0) (cgst, sgst) = A4BillMath.SplitGst(d.Items.Sum(i => i.GstAmount));

        var total = A4BillMath.Money(d.GrandTotal);
        var money = A4BillMath.Breakup(rows, d.BillDiscount ?? d.TotalDiscount, cgst, sgst, 0, d.FreightCharges, total, d.RoundOff);
        var paid = Clamp(d.PaidAtBilling ?? (estimate ? 0 : d.ReceivedAmount), total);

        var title = estimate ? Estimate.ToUpperInvariant() : PrintCopyLabels.TaxInvoiceTitle;
        if (d.CopyLabel.Length > 0) title = $"{title} - {d.CopyLabel}";

        var notes = new List<string>();
        // The tender line only when it tells the same story as "Paid" (a later settlement is in the trail instead).
        if (!d.HasPaymentHistory && paid > 0 && A4BillMath.Money(d.CashAmount + d.BankAmount) == paid)
            notes.Add($"Paid by: {Tender("Cash", d.CashAmount)}{(d.CashAmount > 0 && d.BankAmount > 0 ? ", " : string.Empty)}{Tender("Bank/UPI", d.BankAmount)}");
        Add(notes, string.Empty, d.Narration);

        return Header(new A4BillModel(), d.FirmName, d.FirmAddress, d.FirmEmail, d.FirmGstin, d.SignatureUrl) with
        {
            Title = title,
            PartyHeading = estimate && documentKey == PrintDocKeys.SaleInvoice ? "Estimate To:" : "Bill To:",
            PartyName = d.CustomerName,
            PartyLines = PartyLines(d.CustomerAddress, d.CustomerMobile, d.CustomerGstin),
            PlaceOfSupply = GstStateCodes.PlaceOfSupply(d.CustomerGstin, d.FirmGstin),
            InvoiceNo = d.BillNo,
            Dated = Date(d.BillDate),
            PoNo = d.PoNumber,
            Salesperson = d.Salesperson,
            TimeStamp = TimeStamp(d.BillDate),
            Items = rows,
            Lines = A4BillMath.Lines(money, estimate ? null : A4BillMath.SameRate(d.Items.Select(i => i.GstPercent))),
            TotalQty = rows.Sum(r => r.Qty),
            Total = total,
            Paid = paid,
            Balance = total - paid,
            AmountInWords = A4BillFormat.Words(total),
            Notes = notes,
            PaymentTrail = d.PaymentHistory,
            Payments = d.Payments,
            ShowCustomerTerms = true,
        };
    }

    public static A4BillModel FromPurchase(PurchasePrintData d)
    {
        var rows = d.Items.Select((i, n) => Row(n, i.ProductName, i.Qty, i.FreeQty, i.Unit, i.TaxableRate, i.TotalTaxable, i.TotalAmount)).ToList();

        var gst = d.GstAmount ?? d.Items.Sum(i => i.TotalAmount - i.TotalTaxable);
        var interState = !string.IsNullOrWhiteSpace(d.StateType) && !string.Equals(d.StateType, Within, StringComparison.OrdinalIgnoreCase);
        var (cgst, sgst) = interState ? (0m, 0m) : A4BillMath.SplitGst(gst);

        var total = A4BillMath.Money(d.GrandTotal);
        var money = A4BillMath.Breakup(rows, d.BillDiscount ?? d.TotalDiscount, cgst, sgst, interState ? gst : 0,
            d.FreightCharges, total, d.RoundOff);
        var paid = Clamp(d.PaidAtBilling ?? 0, total);

        var notes = new List<string>();
        Add(notes, "Ref. person: ", d.RefBillPerson);

        return Header(new A4BillModel(), d.FirmName, d.FirmAddress, d.FirmEmail, d.FirmGstin, d.SignatureUrl) with
        {
            Title = "PURCHASE INVOICE",
            PartyHeading = "Supplier:",
            PartyName = d.SupplierName,
            PartyLines = PartyLines(d.SupplierAddress, d.SupplierMobile, d.SupplierGstin),
            PlaceOfSupply = GstStateCodes.PlaceOfSupply(d.FirmGstin),
            InvoiceNo = d.BillNo,
            Dated = Date(d.BillDate),
            PoNo = d.RefBillNo,
            TimeStamp = TimeStamp(d.BillDate),
            Items = rows,
            Lines = A4BillMath.Lines(money, A4BillMath.SameRate(d.Items.Select(i => i.GstPercent)), A4BillMath.DiscountOnPurchase),
            TotalQty = rows.Sum(r => r.Qty),
            Total = total,
            Paid = paid,
            Balance = total - paid,
            AmountInWords = A4BillFormat.Words(total),
            Notes = notes,
            Payments = d.Payments,
        };
    }

    public static A4BillModel FromSaleReturn(SaleReturnPrintData d)
    {
        var rows = d.Items.Select((r, n) => ReturnRow(n, r.ProductName, r.Qty, r.Unit, r.Rate, r.Amount, r.Taxable)).ToList();
        var total = A4BillMath.Money(d.ReturnTotal);
        var money = ReturnBreakup(rows, d.Items.Any(r => r.Taxable.HasValue), d.Items.Sum(r => r.Gst), d.BillDiscount, total);

        var exchange = d.HasExchange ? A4BillMath.Money(d.ExchangeTotal) : 0;
        var net = total - exchange;   // positive = we owe the customer
        var collect = d.SettlementDirection == CollectDirection;
        var even = d.SettlementDirection == NoDirection;
        var owed = even ? 0 : Math.Max(0, collect ? -net : net);
        var moved = even ? 0 : Clamp(d.MoneyMoved ?? d.SettlementAmount, owed);

        var notes = new List<string>();
        Add(notes, "Store: ", d.StoreName);
        Add(notes, "Mode: ", d.ReturnMode);
        Add(notes, "Reason: ", string.Join(" - ", new[] { d.ReasonCode, d.Reason }.Where(s => !string.IsNullOrWhiteSpace(s))));
        Add(notes, "Disposition: ", d.DispositionLabel);
        notes.AddRange(d.SettlementBreakdown);
        if (owed - moved > 0) notes.Add(collect ? "Balance is due from the customer." : "Balance is credited to the customer's account.");

        var original = d.OriginalBillNo;
        if (!string.IsNullOrWhiteSpace(d.OriginalBillDate)) original = $"{original} dt {d.OriginalBillDate}";

        return Header(new A4BillModel(), d.FirmName, d.FirmAddress, d.FirmEmail, d.FirmGstin, d.SignatureUrl) with
        {
            Title = "CREDIT NOTE",
            PartyHeading = "Returned By:",
            PartyName = d.CustomerName,
            PartyLines = PartyLines(string.Empty, d.CustomerMobile, d.CustomerGstin),
            PlaceOfSupply = GstStateCodes.PlaceOfSupply(d.CustomerGstin, d.FirmGstin),
            InvoiceNoLabel = "Credit Note No.",
            InvoiceNo = d.ReturnNo,
            Dated = Date(d.ReturnDate),
            PoLabel = "Original Invoice No.",
            PoNo = original,
            TimeStamp = TimeStamp(d.ReturnDate),
            ItemsTitle = "Items Returned",
            Items = rows,
            LeadTable = d.HasOriginal
                ? new A4BillTable("Original Invoice",
                    d.OriginalItems.Select((r, n) => new A4BillRow(n + 1, r.ProductName, r.Qty, r.Unit, r.Rate, r.Amount)).ToList(),
                    new[] { new A4BillLine("Original Bill Total", d.OriginalBillTotal) })
                : null,
            TailTable = d.HasExchange
                ? new A4BillTable("Exchange Items (incl. GST)",
                    // Rate incl. GST, so rate x qty matches the amount shown.
                    d.ExchangeItems.Select((r, n) => new A4BillRow(n + 1, r.ProductName, r.Qty, r.Unit,
                        r.Qty != 0 ? A4BillMath.Money(r.Amount / r.Qty) : r.Rate, r.Amount)).ToList(),
                    new[]
                    {
                        new A4BillLine("Exchange Total", exchange),
                        new A4BillLine(net < 0 ? "Net payable by customer" : "Net payable to customer", Math.Abs(net)),
                    })
                : null,
            Lines = A4BillMath.Lines(money, A4BillMath.SameRate(d.Items.Select(r => r.GstPercent)), "Discount"),
            TotalQty = rows.Sum(r => r.Qty),
            TotalLabel = d.HasExchange ? "Return Total" : "Total",
            Total = total,
            PaidLabel = collect ? "Received" : "Refunded",
            Paid = moved,
            Balance = owed - moved,
            IsReturn = !collect,
            AmountInWords = A4BillFormat.Words(total),
            Notes = notes,
            ShowCustomerTerms = true,
        };
    }

    public static A4BillModel FromPurchaseReturn(PurchaseReturnPrintData d)
    {
        var rows = d.Items.Select((r, n) => ReturnRow(n, r.ProductName, r.Qty, r.Unit, r.Rate, r.Amount, r.Taxable)).ToList();
        var total = A4BillMath.Money(d.GrandTotal);
        var hasTaxable = d.Items.Any(r => r.Taxable.HasValue);
        var money = ReturnBreakup(rows, hasTaxable, hasTaxable ? d.Items.Sum(r => r.Gst) : 0, d.BillDiscount, total);

        var received = PurchaseCashRefunds.Contains(d.SettlementType) ? total : 0;
        var balance = d.SettlementType == PurchaseReplacement ? 0 : total - received;

        var notes = new List<string>();
        Add(notes, "Category: ", d.ReturnCategory);
        Add(notes, "Reason: ", string.Join(" - ", new[] { d.ReasonCode, d.Reason }.Where(s => !string.IsNullOrWhiteSpace(s))));
        Add(notes, "Settlement: ", d.SettlementType.Replace('_', ' '));

        return Header(new A4BillModel(), d.FirmName, d.FirmAddress, d.FirmEmail, d.FirmGstin, d.SignatureUrl) with
        {
            Title = "DEBIT NOTE",
            PartyHeading = "Returned To:",
            PartyName = d.SupplierName,
            PartyLines = PartyLines(d.SupplierAddress, d.SupplierMobile, d.SupplierGstin),
            PlaceOfSupply = GstStateCodes.PlaceOfSupply(d.FirmGstin),
            InvoiceNoLabel = "Debit Note No.",
            InvoiceNo = d.ReturnNo,
            Dated = Date(d.ReturnDate),
            PoLabel = "Original Bill No.",
            PoNo = d.OriginalBillNo,
            TimeStamp = TimeStamp(d.ReturnDate),
            Items = rows,
            Lines = A4BillMath.Lines(money, A4BillMath.SameRate(d.Items.Select(r => r.GstPercent)), "Discount"),
            TotalQty = rows.Sum(r => r.Qty),
            Total = total,
            PaidLabel = "Received",
            Paid = received,
            Balance = balance,
            IsReturn = true,
            AmountInWords = A4BillFormat.Words(total),
            Notes = notes,
        };
    }

    // ── shared pieces ─────────────────────────────────────────────

    private static A4BillModel Header(A4BillModel model, string name, string address, string email, string gstin, string signature)
    {
        var tax = gstin?.Trim() ?? string.Empty;
        return model with
        {
            FirmName = name,
            FirmAddress = address,
            FirmEmail = email,
            FirmGstin = tax,
            // A GSTIN embeds the PAN in characters 3-12.
            FirmPan = tax.Length == 15 ? tax.Substring(2, 10) : string.Empty,
            Logo = PrintBranding.Logo,
            SignatureUrl = signature,
        };
    }

    private static A4BillRow Row(int index, string name, decimal qty, decimal freeQty, string unit,
        decimal taxableRate, decimal taxable, decimal total)
    {
        // Lines without a stored taxable value carry no GST: their total is the amount.
        var amount = A4BillMath.Money(taxable != 0 ? taxable : total);
        var rate = taxableRate != 0 ? taxableRate : qty != 0 ? amount / qty : 0;
        var description = freeQty > 0 ? $"{name} + {freeQty:0.##} free" : name;
        return new A4BillRow(index + 1, description, qty, unit, A4BillMath.Money(rate), amount);
    }

    private static A4BillRow ReturnRow(int index, string name, decimal qty, string unit, decimal rate, decimal amount, decimal? taxable)
    {
        if (taxable is not { } value) return new A4BillRow(index + 1, name, qty, unit, rate, A4BillMath.Money(amount));
        var before = A4BillMath.Money(value);
        return new A4BillRow(index + 1, name, qty, unit, qty != 0 ? A4BillMath.Money(before / qty) : rate, before);
    }

    private static A4Breakup ReturnBreakup(IReadOnlyList<A4BillRow> rows, bool hasTaxable, decimal gst, decimal discount, decimal total)
    {
        var (cgst, sgst) = hasTaxable ? A4BillMath.SplitGst(gst) : (0m, 0m);
        return A4BillMath.Breakup(rows, discount, cgst, sgst, 0, 0, total);
    }

    private static IReadOnlyList<string> PartyLines(string address, string mobile, string gstin)
    {
        var lines = new List<string>();
        Add(lines, string.Empty, address);
        Add(lines, "Mobile: ", mobile);
        Add(lines, "GSTIN: ", gstin);
        return lines;
    }

    private static void Add(List<string> lines, string prefix, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) lines.Add(prefix + value.Trim());
    }

    private static string Tender(string label, decimal amount) =>
        amount > 0 ? $"{label} {A4BillFormat.Number(amount)}" : string.Empty;

    private static decimal Clamp(decimal value, decimal max) => Math.Max(0, Math.Min(A4BillMath.Money(value), Math.Max(0, max)));

    private static string Date(DateTime value) => IstDateTime.Format(value, "dd.MM.yy");

    private static string TimeStamp(DateTime value) =>
        value.TimeOfDay == TimeSpan.Zero ? string.Empty : IstDateTime.Format(value, "dd.MM.yy hh:mm:ss tt");
}
