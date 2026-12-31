using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>The Party Statement screen's reads: the account list and one party's detailed ledger.</summary>
public interface IPartyLedgerService
{
    Task<PartyAccountPage> GetAccountsAsync(PartyAccountQuery query);

    /// <summary>The ledger of one party over the inclusive date range (full local days).</summary>
    Task<PartyLedger> GetLedgerAsync(string partyId, DateTime from, DateTime to);

    /// <summary>The server-rendered ledger PDF as raw bytes.</summary>
    Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to);

    /// <summary>Sends the ledger PDF to the party over WhatsApp.</summary>
    Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to);
}
