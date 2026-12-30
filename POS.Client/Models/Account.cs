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

    // Owner: a store, else the warehouse, else central (both null). Populated { _id, name } on lists.
    [JsonPropertyName("storeId")]
    public PopulatedRef? Store { get; set; }

    [JsonPropertyName("warehouseId")]
    public PopulatedRef? Warehouse { get; set; }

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
    public AccountOwnerKind OwnerKind =>
        Store?.HasValue == true ? AccountOwnerKind.Store
        : Warehouse?.HasValue == true ? AccountOwnerKind.Warehouse
        : AccountOwnerKind.Central;

    /// <summary>Store name, warehouse name or "Central (Head Office)".</summary>
    public string OwnerName => OwnerKind switch
    {
        AccountOwnerKind.Store => Store!.Name,
        AccountOwnerKind.Warehouse => string.IsNullOrWhiteSpace(Warehouse!.Name)
            ? Constants.CashEnums.OwnerWarehouseLabel : Warehouse.Name,
        _ => Constants.CashEnums.OwnerCentralLabel,
    };

    public string StoreName => OwnerName;
    /// <summary>Where this account lives, for pickers that list accounts of several stores.</summary>
    public string ScopeText => OwnerName;
    public string ScopeStoreId => Store?.Id ?? string.Empty;

    /// <summary>Picker label that also shows what the account holds (supplier payments), e.g. "HDFC Saving · ••••7950 · ₹12,500.00".</summary>
    public string DisplayNameWithBalance => DisplayName + BalanceSuffix;
    public string BalanceSuffix => $" · ₹{CurrentBalance:N2}";

    /// <summary>
    /// Label for combo display. Central and warehouse accounts name their owner, so head office can
    /// tell them from a store's account of the same name (stores never see them).
    /// </summary>
    public string DisplayName =>
        Id.Length == 0 || OwnerKind == AccountOwnerKind.Store ? NameWithTail : $"{NameWithTail} · {OwnerName}";

    /// <summary>For pickers that mix several stores' accounts: the store is named too.</summary>
    public string LabelWithOwner =>
        OwnerKind == AccountOwnerKind.Store && !string.IsNullOrWhiteSpace(OwnerName)
            ? $"{NameWithTail} · {OwnerName}" : DisplayName;

    /// <summary>Name and account tail only, e.g. "HDFC Saving · ••••7950" (for pickers that show the owner apart).</summary>
    public string NameWithTail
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
