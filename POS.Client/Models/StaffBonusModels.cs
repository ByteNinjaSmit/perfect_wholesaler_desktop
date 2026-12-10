using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.Export;

namespace POS.Client.Models;

public class StaffBonusLeg
{
    [JsonPropertyName("accountId")] public string AccountId { get; set; } = string.Empty;
    [JsonPropertyName("accountName")] public string AccountName { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

/// <summary>A bonus given on its own: money from Cash &amp; Bank, or goods billed to the staff member.</summary>
public class StaffBonusRecord
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("bonusNo")] public string BonusNo { get; set; } = string.Empty;
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
    [JsonPropertyName("method")] public string Method { get; set; } = string.Empty;
    [JsonPropertyName("legs")] public List<StaffBonusLeg> Legs { get; set; } = new();
    [JsonPropertyName("saleInvoiceNo")] public string SaleInvoiceNo { get; set; } = string.Empty;
    [JsonPropertyName("staffId")] public StaffRef? Staff { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("createdBy")] public UserRef? CreatedBy { get; set; }

    [JsonIgnore] public string DateText => StaffDates.Long(Date);
    [JsonIgnore] public string StaffName => Staff?.Display ?? "—";
    [JsonIgnore] public string StoreName => string.IsNullOrWhiteSpace(Store?.Name) ? "—" : Store!.Name;
    [JsonIgnore] public string MethodLabel => StaffBonusConstants.MethodLabel(Method);
    [JsonIgnore] public string AmountText => ExportFormatting.FormatInr(Amount);
    [JsonIgnore] public string GivenBy => string.IsNullOrWhiteSpace(CreatedBy?.Display) ? "—" : CreatedBy!.Display;

    /// <summary>The account(s) the money left, or the sale invoice the goods were billed on.</summary>
    [JsonIgnore]
    public string PaidFromText => Method == StaffBonusConstants.MethodGoods
        ? $"Invoice {SaleInvoiceNo}"
        : Legs.Count == 1
            ? Legs[0].AccountName
            : string.Join(", ", Legs.Select(l => $"{l.AccountName} {ExportFormatting.FormatInr(l.Amount)}"));

    /// <summary>One payslip line, e.g. "01-Dec-2026 · ₹500.00 · Cash &amp; Bank · Diwali".</summary>
    [JsonIgnore]
    public string SlipText => string.Join(" · ", new[]
    {
        DateText, AmountText,
        Method == StaffBonusConstants.MethodGoods ? PaidFromText : MethodLabel,
        Note,
    }.Where(part => !string.IsNullOrWhiteSpace(part)));
}

public class StaffBonusLegRequest
{
    [JsonPropertyName("accountId")] public string AccountId { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

public class GiveStaffBonusRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
    [JsonPropertyName("method")] public string Method { get; set; } = StaffBonusConstants.MethodCashBank;
    [JsonPropertyName("legs")] public List<StaffBonusLegRequest>? Legs { get; set; }
    [JsonPropertyName("saleInvoiceNo")] public string? SaleInvoiceNo { get; set; }
}

/// <summary>How much of a sale invoice can still be given as a goods bonus.</summary>
public class BonusInvoicePreview
{
    [JsonPropertyName("billNo")] public string BillNo { get; set; } = string.Empty;
    [JsonPropertyName("invoiceTotal")] public decimal InvoiceTotal { get; set; }
    [JsonPropertyName("alreadySettled")] public decimal AlreadySettled { get; set; }
    [JsonPropertyName("unpaid")] public decimal Unpaid { get; set; }
    [JsonPropertyName("available")] public decimal Available { get; set; }

    [JsonIgnore]
    public string Summary =>
        $"Invoice {BillNo}: total {ExportFormatting.FormatInr(InvoiceTotal)}, unpaid {ExportFormatting.FormatInr(Unpaid)}, "
        + $"can be given as bonus {ExportFormatting.FormatInr(Available)}";
}

/// <summary>Who the bonus is for: from the staff list or a payroll row.</summary>
public sealed record BonusStaffOption(string Id, string Display, string? StoreId);
