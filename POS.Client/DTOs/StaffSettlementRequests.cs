using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

public class CreateStaffSettlementRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    [JsonPropertyName("cashBankAccountId")] public string? CashBankAccountId { get; set; }
    [JsonPropertyName("saleInvoiceNo")] public string? SaleInvoiceNo { get; set; }
    [JsonPropertyName("reference")] public string? Reference { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }
}
