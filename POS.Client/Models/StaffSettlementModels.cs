using System.Text.Json.Serialization;
using POS.Client.Constants;

namespace POS.Client.Models;

/// <summary>One staff row of GET /staff-settlements/balances: what we owe them and what they owe us.</summary>
public class StaffBalance
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string StoreName { get; set; } = string.Empty;
    /// <summary>Unpaid salary the business owes the staff.</summary>
    [JsonPropertyName("payable")] public decimal Payable { get; set; }
    /// <summary>Open advance / goods credit the staff owes the business.</summary>
    [JsonPropertyName("credit")] public decimal Credit { get; set; }
    [JsonPropertyName("net")] public decimal Net { get; set; }
    [JsonPropertyName("unpaidSalaries")] public int UnpaidSalaries { get; set; }

    public bool HasPayable => Payable > StaffSettlementConstants.MoneyEpsilon;
    public bool HasCredit => Credit > StaffSettlementConstants.MoneyEpsilon;
    public string StoreDisplay => string.IsNullOrWhiteSpace(StoreName) ? "Business" : StoreName;
    public string RoleDisplay => string.IsNullOrWhiteSpace(Role) ? string.Empty : Role.Replace('_', ' ');
}

/// <summary>A past settlement (GET /staff-settlements).</summary>
public class StaffSettlementRecord
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("settlementNo")] public string SettlementNo { get; set; } = string.Empty;
    [JsonPropertyName("direction")] public string Direction { get; set; } = StaffSettlementConstants.DirectionPay;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))]
    [JsonPropertyName("date")] public DateTime? Date { get; set; }
    [JsonPropertyName("appliedToPayable")] public decimal AppliedToPayable { get; set; }
    [JsonPropertyName("excessCredit")] public decimal ExcessCredit { get; set; }
    [JsonPropertyName("saleInvoiceNo")] public string SaleInvoiceNo { get; set; } = string.Empty;
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;

    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string TypeLabel => StaffSettlementConstants.TypeLabel(Type);
    public string DirectionLabel => Direction == StaffSettlementConstants.DirectionReceive ? "Received from staff" : "Paid to staff";
    public string Detail => Type == StaffSettlementConstants.TypeExchange && !string.IsNullOrEmpty(SaleInvoiceNo)
        ? $"Invoice {SaleInvoiceNo}" : string.Empty;
}

/// <summary>How much of a sale invoice's value is still free to be taken as goods.</summary>
public class StaffGoodsInvoicePreview
{
    [JsonPropertyName("billNo")] public string BillNo { get; set; } = string.Empty;
    [JsonPropertyName("invoiceTotal")] public decimal InvoiceTotal { get; set; }
    [JsonPropertyName("alreadySettled")] public decimal AlreadySettled { get; set; }
    [JsonPropertyName("available")] public decimal Available { get; set; }
}
