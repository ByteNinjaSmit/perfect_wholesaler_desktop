using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// ─────────────────────────────────────────────────────────────────────────────
// Write DTOs for the Cash Management modules. Optional props are dropped on
// serialize (WhenWritingNull) because the server's zod schemas reject `null` for
// optional string fields — blanks must arrive as `undefined`.
// ─────────────────────────────────────────────────────────────────────────────

// ── Cash & Bank ─────────────────────────────────────────────────────
/// <summary>Account list / totals filter. <c>Owner</c> = central | warehouse; a strict store excludes the rest.</summary>
public sealed record AccountListFilter(string? StoreId = null, string? Owner = null, bool StrictStore = false);

public class CreateAccountRequest
{
    [JsonPropertyName("type")] public string Type { get; set; } = "bank";
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;

    // Owner: a store, the warehouse, or neither (central).
    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("warehouseId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WarehouseId { get; set; }

    // Stores a head office bank / UPI account is shared with; omitted for any other account.
    [JsonPropertyName("sharedStoreIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? SharedStoreIds { get; set; }

    // Head office and the warehouse also use this store cash drawer; omitted for any other account or user.
    [JsonPropertyName("usedByHeadOffice")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UsedByHeadOffice { get; set; }

    [JsonPropertyName("accountHolderName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountHolderName { get; set; }

    [JsonPropertyName("bankName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BankName { get; set; }

    [JsonPropertyName("branchName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BranchName { get; set; }

    [JsonPropertyName("accountNumber")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountNumber { get; set; }

    [JsonPropertyName("ifsc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Ifsc { get; set; }

    [JsonPropertyName("upiId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UpiId { get; set; }

    [JsonPropertyName("openingBalance")] public decimal OpeningBalance { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class UpdateAccountRequest
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;

    // Both owner fields are always written: null clears it (moving an account to central sends two
    // nulls). The server ignores them for store users and for the system cash account.
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }

    [JsonPropertyName("warehouseId")] public string? WarehouseId { get; set; }

    // Sent (also when empty) only when head office saves a central / warehouse bank or UPI account;
    // left out, the server keeps the sharing as it is.
    [JsonPropertyName("sharedStoreIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? SharedStoreIds { get; set; }

    // Head office and the warehouse also use this store cash drawer; omitted for any other account or user.
    [JsonPropertyName("usedByHeadOffice")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UsedByHeadOffice { get; set; }

    [JsonPropertyName("accountHolderName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountHolderName { get; set; }

    [JsonPropertyName("bankName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BankName { get; set; }

    [JsonPropertyName("branchName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BranchName { get; set; }

    [JsonPropertyName("accountNumber")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountNumber { get; set; }

    [JsonPropertyName("ifsc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Ifsc { get; set; }

    [JsonPropertyName("upiId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UpiId { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class AdjustMoneyRequest
{
    [JsonPropertyName("direction")] public string Direction { get; set; } = "in";
    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    [JsonPropertyName("party")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Party { get; set; }

    [JsonPropertyName("mode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mode { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

public class TransferRequest
{
    [JsonPropertyName("fromAccountId")] public string FromAccountId { get; set; } = string.Empty;
    [JsonPropertyName("toAccountId")] public string ToAccountId { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

// ── Cash sessions ───────────────────────────────────────────────────
public class DenominationPayload
{
    [JsonPropertyName("notes500")] public int Notes500 { get; set; }
    [JsonPropertyName("notes200")] public int Notes200 { get; set; }
    [JsonPropertyName("notes100")] public int Notes100 { get; set; }
    [JsonPropertyName("notes50")] public int Notes50 { get; set; }
    [JsonPropertyName("notes20")] public int Notes20 { get; set; }
    [JsonPropertyName("notes10")] public int Notes10 { get; set; }
    [JsonPropertyName("coins")] public decimal Coins { get; set; }
}

public class OpenSessionRequest
{
    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    // Cash & Bank account the session reconciles against (null = system drawer).
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    [JsonPropertyName("openingDenomination")] public DenominationPayload OpeningDenomination { get; set; } = new();

    // Post an opening adjustment so the account book balance matches the counted drawer.
    [JsonPropertyName("syncOpeningBalance")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SyncOpeningBalance { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }

    // Set only after the user confirmed the "counted 0 vs book balance" warning; omitted otherwise.
    [JsonPropertyName("acknowledgeVariance")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AcknowledgeVariance { get; set; }
}

public class CloseSessionRequest
{
    [JsonPropertyName("closingDenomination")] public DenominationPayload ClosingDenomination { get; set; } = new();

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

// ── Cash exchanges ──────────────────────────────────────────────────
public class CreateExchangeRequest
{
    [JsonPropertyName("direction")] public string Direction { get; set; } = "online_to_cash";
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("onlineMode")] public string OnlineMode { get; set; } = "upi";

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("partyName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PartyName { get; set; }

    [JsonPropertyName("partyMobile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PartyMobile { get; set; }

    [JsonPropertyName("onlineRef")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OnlineRef { get; set; }

    [JsonPropertyName("onlineAccount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OnlineAccount { get; set; }

    [JsonPropertyName("onlineBank")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OnlineBank { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }

    [JsonPropertyName("cashAccountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CashAccountId { get; set; }

    [JsonPropertyName("onlineAccountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OnlineAccountId { get; set; }
}

public class CancelExchangeRequest
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
}

/// <summary>Filters of the Cash ↔ Online list and totals. Dates are yyyy-MM-dd.</summary>
public sealed record CashExchangeQuery(
    string? StoreId = null, string? Direction = null, string? Status = null, string? Search = null,
    string? DateFrom = null, string? DateTo = null);
