using System.Windows.Media;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;

namespace POS.Client.Models.Printing;

public enum A4LineStyle
{
    Normal,
    /// <summary>Printed in brackets (an amount taken off).</summary>
    Paren,
    /// <summary>Short rule under the amount column; carries no text.</summary>
    Rule,
}

/// <summary>One labelled amount below an item table.</summary>
public sealed record A4BillLine(string Label, decimal Amount, A4LineStyle Style = A4LineStyle.Normal)
{
    public bool IsRule => Style == A4LineStyle.Rule;
    public string AmountText => Style switch
    {
        A4LineStyle.Rule => string.Empty,
        A4LineStyle.Paren => $"({A4BillFormat.Number(Amount)})",
        _ => A4BillFormat.Number(Amount),
    };
}

/// <summary>One item row of the A4 bill.</summary>
public sealed record A4BillRow(int No, string Description, decimal Qty, string Unit, decimal Rate, decimal Amount)
{
    public string QtyText => A4BillFormat.Number(Qty);
    public string RateText => A4BillFormat.Number(Rate);
    public string AmountText => A4BillFormat.Number(Amount);
}

/// <summary>A secondary item table (original invoice above the items, exchange items below them).</summary>
public sealed record A4BillTable(string Title, IReadOnlyList<A4BillRow> Rows, IReadOnlyList<A4BillLine> Footer);

/// <summary>Everything the shared A4 bill layout prints; built by <see cref="A4BillMapper"/>.</summary>
public sealed record A4BillModel
{
    public string Title { get; init; } = string.Empty;
    public string PartyHeading { get; init; } = string.Empty;
    public string PartyName { get; init; } = string.Empty;
    public IReadOnlyList<string> PartyLines { get; init; } = Array.Empty<string>();
    public string PlaceOfSupply { get; init; } = string.Empty;

    public string InvoiceNoLabel { get; init; } = "Invoice No.";
    public string InvoiceNo { get; init; } = string.Empty;
    public string Dated { get; init; } = string.Empty;
    public string PoLabel { get; init; } = "Purchase Order No.";
    public string PoNo { get; init; } = string.Empty;
    public string Salesperson { get; init; } = string.Empty;
    public string TimeStamp { get; init; } = string.Empty;

    /// <summary>Title of the main table; only printed when another table accompanies it.</summary>
    public string ItemsTitle { get; init; } = string.Empty;
    public IReadOnlyList<A4BillRow> Items { get; init; } = Array.Empty<A4BillRow>();
    public A4BillTable? LeadTable { get; init; }
    public A4BillTable? TailTable { get; init; }

    public IReadOnlyList<A4BillLine> Lines { get; init; } = Array.Empty<A4BillLine>();
    public decimal TotalQty { get; init; }
    public string TotalLabel { get; init; } = "Total";
    public decimal Total { get; init; }
    public string PaidLabel { get; init; } = "Paid";
    public decimal Paid { get; init; }
    public decimal Balance { get; init; }
    /// <summary>True for credit / debit notes: the balance reduces the party's account.</summary>
    public bool IsReturn { get; init; }
    public decimal? PreviousBalance { get; init; }
    public decimal? Outstanding { get; init; }

    public string AmountInWords { get; init; } = string.Empty;
    public string FirmName { get; init; } = string.Empty;
    public string FirmAddress { get; init; } = string.Empty;
    public string FirmEmail { get; init; } = string.Empty;
    public string FirmGstin { get; init; } = string.Empty;
    public string FirmPan { get; init; } = string.Empty;
    public ImageSource? Logo { get; init; }
    public string SignatureUrl { get; init; } = string.Empty;

    // Below the box: only printed when the bill carries them.
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    public IReadOnlyList<PaymentHistoryEntry> PaymentTrail { get; init; } = Array.Empty<PaymentHistoryEntry>();
    public PaymentHistorySummary? Payments { get; init; }
    public bool ShowCustomerTerms { get; init; }

    public bool HasAddress => !string.IsNullOrWhiteSpace(FirmAddress);
    public bool HasEmail => !string.IsNullOrWhiteSpace(FirmEmail);
    public string EmailText => $"✉ {FirmEmail}";
    public bool HasGstin => !string.IsNullOrWhiteSpace(FirmGstin);
    public string GstinText => string.IsNullOrWhiteSpace(FirmPan) ? $"GSTIN: {FirmGstin}" : $"GSTIN: {FirmGstin}, Tax No. 2: {FirmPan}";
    public bool HasPlaceOfSupply => !string.IsNullOrWhiteSpace(PlaceOfSupply);
    public string PlaceOfSupplyText => $"Place Of Supply: {PlaceOfSupply}";
    public bool HasLeadTable => LeadTable != null;
    public bool HasTailTable => TailTable != null;
    public bool HasItemsTitle => (HasLeadTable || HasTailTable) && ItemsTitle.Length > 0;
    public string TotalQtyText => A4BillFormat.Number(TotalQty);
    public string TotalText => A4BillFormat.Rupees(Total);
    public string PaidText => A4BillFormat.Rupees(Paid);
    public string BalanceText => A4BillFormat.Rupees(Balance);
    public bool HasBalanceRows => PreviousBalance.HasValue && Outstanding.HasValue;
    public string PreviousBalanceText => $"₹ {A4BillFormat.Number(PreviousBalance ?? 0)}";
    public string OutstandingText => A4BillFormat.Rupees(Outstanding ?? 0);
    public string AmountInWordsText => $"Amount (in words) : ₹ {AmountInWords}";
    public string ForFirmText => $"For {FirmName}";
    public bool HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);
    public bool HasNotes => Notes.Count > 0;
    public bool HasPaymentTrail => PaymentTrail.Count > 0;
    public bool HasPayments => Payments is { Legs.Count: > 0 };
}
