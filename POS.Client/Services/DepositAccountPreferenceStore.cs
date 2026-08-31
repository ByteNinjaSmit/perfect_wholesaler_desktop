using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace POS.Client.Services;

/// <summary>
/// Remembers the last Cash &amp; Bank account a sale was deposited into, per store
/// and per tender (cash / UPI-bank). The Payment &amp; Save dialog pre-selects it so
/// the operator does not have to pick from the dropdown on every bill.
///
/// Plain local preference — not security-sensitive, so stored as clear JSON in
/// %AppData%\PerfectWholesaler\deposit-accounts.json (same folder as the session
/// store). All operations are non-fatal: a missing / unreadable file just means
/// "no preference yet".
/// </summary>
internal static class DepositAccountPreferenceStore
{
    private const string CentralKey = "__central__";

    private static readonly string _path = Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
        "PerfectWholesaler", "deposit-accounts.json");

    private sealed class StorePreference
    {
        public string? CashAccountId { get; set; }
        public string? BankAccountId { get; set; }
    }

    private static string Key(string? storeId) =>
        string.IsNullOrWhiteSpace(storeId) ? CentralKey : storeId!;

    private static Dictionary<string, StorePreference> Load()
    {
        try
        {
            if (!File.Exists(_path)) return new();
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<Dictionary<string, StorePreference>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    /// <summary>Last-used (cash, bank) account ids for a store — null when unset.</summary>
    public static (string? CashAccountId, string? BankAccountId) Get(string? storeId)
    {
        var map = Load();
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
        try
        {
            var map = Load();
            var key = Key(storeId);
            if (!map.TryGetValue(key, out var pref))
            {
                pref = new StorePreference();
                map[key] = pref;
            }

            if (!string.IsNullOrWhiteSpace(cashAccountId)) pref.CashAccountId = cashAccountId;
            if (!string.IsNullOrWhiteSpace(bankAccountId)) pref.BankAccountId = bankAccountId;

            var dir = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(_path, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Preference persistence is best-effort — never block a sale on it.
        }
    }
}
