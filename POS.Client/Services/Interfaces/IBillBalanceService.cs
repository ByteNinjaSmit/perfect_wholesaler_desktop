using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IBillBalanceService
{
    /// <summary>The party's balance around one saved document. Never throws: failures come back as unavailable.</summary>
    Task<BillBalance> GetAsync(string docType, string documentId);
}
