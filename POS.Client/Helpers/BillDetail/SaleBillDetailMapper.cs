using POS.Client.Models;
using POS.Client.Models.BillDetail;
using static POS.Client.Helpers.BillDetail.BillDetailFormat;

namespace POS.Client.Helpers.BillDetail;

/// <summary>
/// <see cref="SaleDetail"/> (GET /sales/:id) → read-only <see cref="BillDetailDocument"/>.
/// The line / totals / payment pieces are shared with <see cref="FranchiseBillDetailMapper"/>
/// because a franchise sale is the same document shape.
/// </summary>
public static class SaleBillDetailMapper
{
    private const string EstimateBillType = "estimate";

    public static BillDetailDocument From(SaleDetail d, string? storeName)
    {
        ArgumentNullException.ThrowIfNull(d);
        var lines = BuildLines(d);

        var extra = new List<string>();
        if (!string.IsNullOrWhiteSpace(d.CustomerMarathiName)) extra.Add(d.CustomerMarathiName.Trim());
        if (!string.IsNullOrWhiteSpace(d.CustomerAadhar))      extra.Add($"Aadhaar: {d.CustomerAadhar.Trim()}");

        return new BillDetailDocument
        {
            Title         = TitleSale,
            BillNo        = d.BillNo,
            BillDate      = d.BillDate,
            StatusLabel   = StatusLabel(d.Status),
            BillTypeLabel = BillTypeLabel(d),
            ScopeLabel    = storeName?.Trim() ?? string.Empty,
            Party = new BillParty
            {
                Heading    = "Customer",
                Name       = string.IsNullOrWhiteSpace(d.Customer?.Name) ? "Walk-in" : d.Customer!.Name,
                Mobile     = d.Customer?.Mobile  ?? string.Empty,
                Address    = d.Customer?.Address ?? string.Empty,
                Gstin      = d.Customer?.Gstin   ?? string.Empty,
                ExtraLines = extra,
            },
            HeaderFields = BuildHeaderFields(d, includeSalesman: true),
            Lines        = lines,
            Totals       = BuildTotals(d),
            TaxSummary   = BuildTaxSummary(lines),
            Payments     = BuildPayments(d),
            GrandTotal   = d.BillTotal,
        };
    }

    internal static bool IsEstimate(SaleDetail d) =>
        string.Equals(d.BillType, EstimateBillType, StringComparison.OrdinalIgnoreCase);

    /// <summary>"Estimate" for quotations, else the tender ("Cash", "UPI", "Credit"…).</summary>
    internal static string BillTypeLabel(SaleDetail d)
    {
        if (IsEstimate(d)) return "Estimate";
        var tender = TenderLabel(d.IsCredit ? "credit" : d.PaymentMethod);
        return Join(" · ", tender, d.IsWholesale ? "Wholesale" : null);
    }

    internal static List<BillDetailLine> BuildLines(SaleDetail d) =>
        d.Items.Select((it, i) => new BillDetailLine
        {
            No              = i + 1,
            Name            = ItemName(it.ProductName, i + 1),
            Qty             = it.Qty,
            FreeQty         = it.FreeQty,
            Unit            = it.Unit,
            Mrp             = it.Mrp,
            Rate            = it.RetailRate > 0 ? it.RetailRate : it.Rate,
            DiscountPercent = it.DiscountPercent,
            GstPercent      = it.GstPercent,
            Taxable         = it.TaxableAmount,
            Gst             = it.GstAmount,
            Total           = it.TotalAmount,
        }).ToList();

    internal static List<BillDetailField> BuildHeaderFields(SaleDetail d, bool includeSalesman)
    {
        var fields = new List<BillDetailField>();
        if (!IsEstimate(d)) AddField(fields, "Payment status", Humanize(d.PaymentStatus));
        if (includeSalesman) AddField(fields, "Salesman", Join(" - ", d.SalesmanCode, d.SalesmanName));
        AddField(fields, "Ref bill", Join(" / ", d.RefBillPerson, d.RefBillNo));
        AddField(fields, "Narration", d.Narration);
        return fields;
    }

    internal static List<BillDetailAmount> BuildTotals(SaleDetail d)
    {
        var s = d.Summary;
        return BillDetailFormat.BuildTotals(
            taxable:    s?.TaxableAmount ?? 0,
            cgst:       s?.CgstAmount ?? 0,
            sgst:       s?.SgstAmount ?? 0,
            igst:       0,
            discount:   s?.OverallDiscountAmount ?? 0,
            freight:    d.FreightCharges,
            roundOff:   s?.RoundOff ?? 0,
            grandTotal: d.BillTotal);
    }

    /// <summary>
    /// Tender legs of a sale: Cash and UPI/Bank (via <see cref="SaleReceiptBuilder.ResolveTenderSplit"/>,
    /// so the split matches the printed receipt), credit legs, paid, change returned and due.
    /// Estimates settle nothing → no payment rows.
    /// </summary>
    internal static List<BillDetailAmount> BuildPayments(SaleDetail d)
    {
        var rows = new List<BillDetailAmount>();
        if (IsEstimate(d)) return rows;

        var (cash, bank) = SaleReceiptBuilder.ResolveTenderSplit(d);
        AddIfNonZero(rows, TenderLabel("cash"), cash);
        AddIfNonZero(rows, BankTenderLabel(d), bank);

        decimal creditLegs = d.PaymentSplits
            .Where(p => string.Equals(p.Method, "credit", StringComparison.OrdinalIgnoreCase))
            .Sum(p => p.Amount);
        AddIfNonZero(rows, TenderLabel("credit"), creditLegs);

        rows.Add(new BillDetailAmount(LabelPaid, d.PaidAmount));
        // Credit bills show when each part was paid / received so the due can be traced day by day.
        foreach (var h in SalePaymentHistory.Build(d))
            rows.Add(new BillDetailAmount($"{h.DateText}  {h.Label}", h.Amount, h.IsCredit ? "on account" : string.Empty));
        AddIfNonZero(rows, "Change returned", d.ReturnAmount);
        AddIfNonZero(rows, "Exchange due", d.ExchangeDueAmount);
        if (!IsZero(d.AmountDue)) rows.Add(new BillDetailAmount(LabelDue, d.AmountDue, IsEmphasis: true));
        return rows;
    }

    /// <summary>"UPI", "Bank", "UPI + Card"… from the non-cash legs; "UPI / Bank" when unknown.</summary>
    private static string BankTenderLabel(SaleDetail d)
    {
        var methods = d.PaymentSplits
            .Select(p => p.Method?.Trim().ToLowerInvariant() ?? string.Empty)
            .Where(m => m is not ("" or "cash" or "credit"))
            .Distinct()
            .Select(TenderLabel)
            .ToList();
        if (methods.Count > 0) return string.Join(" + ", methods);

        var single = d.PaymentMethod?.Trim().ToLowerInvariant();
        return single is "upi" or "bank" or "card" or "online" ? TenderLabel(single) : "UPI / Bank";
    }
}
