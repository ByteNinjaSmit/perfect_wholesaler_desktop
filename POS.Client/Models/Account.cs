using System.Text.Json.Serialization;
using POS.Client.Services.Export;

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

    private List<PopulatedRef> _sharedStores = new();

    /// <summary>Stores a head office bank / UPI account is also open to. Empty = not shared (or an older server).</summary>
    [JsonPropertyName("sharedStoreIds")]
    public List<PopulatedRef> SharedStores
    {
        get => _sharedStores;
        set => _sharedStores = value?.Where(s => s?.HasValue == true).ToList() ?? new();
    }

    /// <summary>A store's cash drawer that head office and the warehouse use too (absent from an older server).</summary>
    [JsonPropertyName("usedByHeadOffice")]
    public bool UsedByHeadOffice { get; set; }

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

    /// <summary>Set by the account list for a user who may use the account but not edit, adjust or delete it.</summary>
    [JsonIgnore]
    public bool IsChangeLocked { get; set; }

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

    /// <summary>
    /// The owner, and who else may use it: "Central (Head Office) · also SANGMNER" or, for a shared drawer,
    /// "SANGMNER · also Central (Head Office)".
    /// </summary>
    public string OwnerText
    {
        get
        {
            var others = SharedStores.Select(s => s.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            if (UsedByHeadOffice && OwnerKind == AccountOwnerKind.Store) others.Add(Constants.CashEnums.OwnerCentralLabel);
            return others.Count == 0 ? OwnerName : $"{OwnerName} · also {string.Join(", ", others)}";
        }
    }

    /// <summary>
    /// "Head office may use it" (and the warehouse): no store owns it, or the owning store shares its drawer.
    /// </summary>
    public bool IsHeadOfficeAccount => ScopeStoreId.Length == 0 || UsedByHeadOffice;

    public bool IsOwnedByStore(string? storeId) => !string.IsNullOrEmpty(storeId) && ScopeStoreId == storeId;
    public bool IsSharedWithStore(string? storeId) =>
        !string.IsNullOrEmpty(storeId) && SharedStores.Any(s => s.Id == storeId);

    /// <summary>"This store may use it": it owns the account, or head office shares it with the store.</summary>
    public bool IsUsableByStore(string? storeId) => IsOwnedByStore(storeId) || IsSharedWithStore(storeId);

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
    public string DisplayName => NamesOwner ? $"{NameWithTail} · {OwnerName}" : NameWithTail;

    // A store's account goes by its own name, except a drawer head office uses too: head office must see whose it is.
    private bool NamesOwner => Id.Length > 0
        && (OwnerKind != AccountOwnerKind.Store || (UsedByHeadOffice && !string.IsNullOrWhiteSpace(OwnerName)));

    /// <summary>For pickers that mix several stores' accounts: the store is named too.</summary>
    public string LabelWithOwner =>
        OwnerKind == AccountOwnerKind.Store && !string.IsNullOrWhiteSpace(OwnerName)
            ? $"{NameWithTail} · {OwnerName}" : DisplayName;

    /// <summary>Name and account tail only, e.g. "HDFC Saving · ••••7950" (for pickers that show the owner apart).</summary>
    public string NameWithTail => Tail.Length == 0 ? Name : $"{Name} · {Tail}";

    // What tells accounts of one type apart: the UPI handle, or the last digits (else the bank).
    private string Tail
    {
        get
        {
            var tail = Type switch
            {
                "upi"  => UpiId,
                "bank" => string.IsNullOrWhiteSpace(AccountNumber)
                    ? BankName
                    : "••••" + (AccountNumber.Length > 4 ? AccountNumber[^4..] : AccountNumber),
                _      => string.Empty,
            };
            return string.IsNullOrWhiteSpace(tail) ? string.Empty : tail;
        }
    }

    // ── Two-line picker ──
    /// <summary>Line 1: the name; central, warehouse and shared-drawer accounts also name their owner.</summary>
    public string PickerName => NamesOwner ? $"{Name} · {OwnerName}" : Name;

    /// <summary>Line 2, e.g. "Bank · ••••1929 · Bal ₹1,25,012.00". Two parts, so only the first is ever cut.</summary>
    public string PickerKind => Tail.Length == 0 ? TypeLabel : $"{TypeLabel} · {Tail}";
    public string PickerBalance =>
        BalanceHidden ? string.Empty : $" · Bal {ExportFormatting.FormatInr(CurrentBalance)}";
    public string PickerDetail => PickerKind + PickerBalance;

    public string PickerToolTip => $"{PickerName}\n{PickerDetail}";
}
