using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface ICashBankService
{
    /// <summary>
    /// List active Cash &amp; Bank accounts. When <paramref name="storeId"/> is
    /// provided, returns that store's cash drawer plus business-level accounts.
    /// </summary>
    Task<List<Account>> GetAccountsAsync(string? storeId = null);
}
