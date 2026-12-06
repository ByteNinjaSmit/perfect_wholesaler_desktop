using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Party (customer / supplier) account statement: view, PDF download, WhatsApp send (/ledger/parties/:id/statement*).</summary>
public interface IPartyStatementService
{
    /// <summary>The statement for <paramref name="partyId"/> over the inclusive date range (full local days).</summary>
    Task<PartyStatement> GetStatementAsync(string partyId, DateTime from, DateTime to);

    /// <summary>The server-rendered statement PDF as raw bytes.</summary>
    Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to);

    /// <summary>Settles the party's outstanding through Cash &amp; Bank accounts (pay supplier / receive from customer).</summary>
    Task<(bool Success, string Message)> SettleAsync(string partyId, SettleSaleRequest request);

    /// <summary>Sends the statement PDF to the party over WhatsApp.</summary>
    Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to);
}
