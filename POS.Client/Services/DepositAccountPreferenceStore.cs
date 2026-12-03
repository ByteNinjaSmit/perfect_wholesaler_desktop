using System.Collections.Generic;
using POS.Client.Constants;
using POS.Client.Services.LocalStore;

namespace POS.Client.Services;

/// <summary>
/// Remembers the last Cash &amp; Bank account a sale was deposited into, per store
/// and per tender (cash / UPI-bank). The Payment &amp; Save dialog pre-selects it so
/// the operator does not have to pick from the dropdown on every bill.
///
/// Plain local preference — not security-sensitive, so stored as clear JSON in
/// %AppData%\PerfectWholesaler\deposit-accounts.json (same folder as the session
/// store). Built on <see cref="LocalJsonFileStore"/>; the file path and JSON shape
/// (<c>{ "storeId": { "CashAccountId", "BankAccountId" } }</c>) are unchanged.
/// All operations are non-fatal: a missing / unreadable file just means
/// "no preference yet". Intentionally per device + store, not per user: a drawer
/// belongs to the store.
/// </summary>
internal static class DepositAccountPreferenceStore
{
    private const string CentralKey = "__central__";

    private static readonly LocalJsonFileStore PreferenceFile = new(LocalStorePaths.DepositAccountsFile);

    private sealed class StorePreference
    {
        public string? CashAccountId { get; set; }
        public string? BankAccountId { get; set; }
    }

    private static string Key(string? storeId) =>
        string.IsNullOrWhiteSpace(storeId) ? CentralKey : storeId!;

    /// <summary>Last-used (cash, bank) account ids for a store — null when unset.</summary>
    public static (string? CashAccountId, string? BankAccountId) Get(string? storeId)
    {
        var map = PreferenceFile.Read<Dictionary<string, StorePreference>>();
        return map.TryGetValue(Key(storeId), out var pref)
            ? (pref.CashAccountId, pref.BankAccountId)
            : (null, null);
    }

    /// <summary>
    /// Persist the accounts chosen on this sale. A null id leaves that tender's
    /// remembered value untouched (e.g. a cash-only bill keeps the last bank pick).
    /// </summary>
    public static void Remember(string? storeId, string? cashAccountId, string? bankAccountId)
    {
        if (string.IsNullOrWhiteSpace(cashAccountId) && string.IsNullOrWhiteSpace(bankAccountId)) return;

        PreferenceFile.Update<Dictionary<string, StorePreference>>(map =>
        {
            var key = Key(storeId);
            if (!map.TryGetValue(key, out var pref))
            {
                pref = new StorePreference();
                map[key] = pref;
            }

            if (!string.IsNullOrWhiteSpace(cashAccountId)) pref.CashAccountId = cashAccountId;
            if (!string.IsNullOrWhiteSpace(bankAccountId)) pref.BankAccountId = bankAccountId;
        });
    }
}
