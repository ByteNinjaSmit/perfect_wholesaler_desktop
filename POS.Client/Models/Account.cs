using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// A Cash &amp; Bank account (cash drawer, bank account, or UPI handle).
/// Mirrors the server `Account` model — only the fields the POS needs.
/// </summary>
public class Account
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>cash | bank | upi</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("accountNumber")]
    public string AccountNumber { get; set; } = string.Empty;

    [JsonPropertyName("upiId")]
    public string UpiId { get; set; } = string.Empty;

    [JsonPropertyName("bankName")]
    public string BankName { get; set; } = string.Empty;

    [JsonPropertyName("currentBalance")]
    public decimal CurrentBalance { get; set; }

    [JsonPropertyName("isSystem")]
    public bool IsSystem { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    public bool IsCash => string.Equals(Type, "cash", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Label for combo display, e.g. "HDFC Saving · ••••7950".</summary>
    public string DisplayName
    {
        get
        {
            var tail = Type switch
            {
                "upi"  => string.IsNullOrWhiteSpace(UpiId) ? string.Empty : UpiId,
                "bank" => string.IsNullOrWhiteSpace(AccountNumber)
                    ? BankName
                    : "••••" + (AccountNumber.Length > 4 ? AccountNumber[^4..] : AccountNumber),
                _      => string.Empty,
            };
            return string.IsNullOrWhiteSpace(tail) ? Name : $"{Name} · {tail}";
        }
    }
}
