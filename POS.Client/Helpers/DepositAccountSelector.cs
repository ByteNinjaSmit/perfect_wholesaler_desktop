using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Which Cash &amp; Bank account a deposit / refund picker pre-selects. Pure rule, shared
/// by the Payment &amp; Save dialog, the refund dialog, Receive-due and the legacy return
/// window:
/// <list type="number">
/// <item>the remembered account, while it is still in this bill's scope;</item>
/// <item>else this store's own account, then one head office shares with it;</item>
/// <item>else (central / warehouse scope) a head-office account: non-<c>WEB-</c>, then a store drawer head
/// office shares, then system;</item>
/// <item>else the first non-<c>WEB-</c> account.</item>
/// </list>
/// Returns null only for an empty list.
/// </summary>
public static class DepositAccountSelector
{
    public const string WebAccountPrefix = "WEB-";

    public static bool IsWebAccount(Account a) =>
        a.Name.StartsWith(WebAccountPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A remembered account is only honoured while it is valid for this scope: central /
    /// warehouse bills (no store) must not default to a store's own drawer (unless head office shares it), and a
    /// store must not default to another store's drawer. Accounts no store owns (shared ones included) are
    /// valid everywhere.
    /// </summary>
    public static bool InScope(Account a, string? storeId) => string.IsNullOrWhiteSpace(storeId)
        ? a.IsHeadOfficeAccount
        : string.IsNullOrEmpty(a.ScopeStoreId) || a.IsUsableByStore(storeId);

    public static Account? Pick(IReadOnlyList<Account>? accounts, string? preferredId, string? storeId)
    {
        if (accounts == null || accounts.Count == 0) return null;

        var match = string.IsNullOrWhiteSpace(preferredId)
            ? null
            : accounts.FirstOrDefault(a => a.Id == preferredId && InScope(a, storeId));

        // No memory yet: prefer the account that belongs to THIS store (its own drawer / UPI), then one
        // shared with it, over whichever account sorts first (often a head-office account).
        var storeOwn = string.IsNullOrWhiteSpace(storeId)
            ? null
            : accounts.FirstOrDefault(a => a.IsOwnedByStore(storeId))
              ?? accounts.FirstOrDefault(a => a.IsSharedWithStore(storeId));

        // Central / warehouse scope with no memory: prefer a head-office account.
        // E-commerce ("WEB-…") accounts are never the right default for a counter / warehouse bill.
        var headOffice = string.IsNullOrWhiteSpace(storeId)
            ? accounts
                .Where(a => a.IsHeadOfficeAccount)
                .OrderBy(IsWebAccount)
                .ThenByDescending(a => a.UsedByHeadOffice)
                .ThenByDescending(a => a.IsSystem)
                .FirstOrDefault()
            : null;

        return match ?? storeOwn ?? headOffice ?? accounts.OrderBy(IsWebAccount).First();
    }
}
