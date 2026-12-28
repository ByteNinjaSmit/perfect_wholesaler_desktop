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

    [JsonPropertyName("accountHolderName")]
    public string AccountHolderName { get; set; } = string.Empty;

    [JsonPropertyName("branchName")]
    public string BranchName { get; set; } = string.Empty;

    [JsonPropertyName("ifsc")]
    public string Ifsc { get; set; } = string.Empty;

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;

    // Populated { _id, name } on reads; null = business-level (all stores).
    [JsonPropertyName("storeId")]
    public PopulatedRef? Store { get; set; }

    [JsonPropertyName("currentBalance")]
    public decimal CurrentBalance { get; set; }

    /// <summary>Balance and date entered when the account was created; null when the server did not send them.</summary>
    [JsonPropertyName("openingBalance")]
    public decimal? OpeningBalance { get; set; }

    [JsonPropertyName("openingDate")]
    public DateTime? OpeningDate { get; set; }

    [JsonPropertyName("isSystem")]
    public bool IsSystem { get; set; }

    /// <summary>True once the account has any ledger entry (server flag on the list).</summary>
    [JsonPropertyName("hasTransactions")]
    public bool HasTransactions { get; set; }

    /// <summary>Delete is offered only for non-system accounts that have no entries.</summary>
    public bool IsDeletable => !IsSystem && !HasTransactions;

    // Combo boxes / UI Automation read this when no DisplayMemberPath is set (B-14).
    public override string ToString() => Name;

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;

    /// <summary>Bill payment corrections only: the server does not show this user the balance (sent as 0).</summary>
    [JsonPropertyName("balanceHidden")]
    public bool BalanceHidden { get; set; }

    /// <summary>Bill payment corrections only: false for an account kept for the payment it already holds.</summary>
    [JsonPropertyName("selectable")]
    public bool Selectable { get; set; } = true;

    public bool IsCash => string.Equals(Type, "cash", System.StringComparison.OrdinalIgnoreCase);

    // ── Binding-friendly projections ──
    public string TypeLabel => Constants.CashEnums.AccountTypeLabel(Type);
    public string TypeColor => Constants.CashEnums.AccountTypeColor(Type);
    public string StoreName => Store?.Name ?? "All Stores";
    /// <summary>Where this account lives, for pickers that list accounts of several stores.</summary>
    public string ScopeText => Store?.Name ?? "Business-level";
    public string ScopeStoreId => Store?.Id ?? string.Empty;

    /// <summary>Picker label that also shows what the account holds (supplier payments), e.g. "HDFC Saving · ••••7950 · ₹12,500.00".</summary>
    public string DisplayNameWithBalance => $"{DisplayName} · ₹{CurrentBalance:N2}";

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
