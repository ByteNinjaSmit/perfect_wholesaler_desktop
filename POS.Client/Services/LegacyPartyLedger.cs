using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// The same screen fed by a server that only has the older endpoints: suppliers from the party master, customers
/// from the list of those who owe, and the plain statement turned into ledger lines.
/// </summary>
public class LegacyPartyLedger
{
    private const int SupplierPageSize = 100;
    private const int MaxSupplierPages = 20;

    private readonly IPartyStatementService _statements;
    private readonly IPartyService _parties;
    private readonly IPaymentReminderService _reminders;

    public LegacyPartyLedger(IPartyStatementService statements, IPartyService parties, IPaymentReminderService reminders)
    {
        _statements = statements;
        _parties = parties;
        _reminders = reminders;
    }

    public async Task<PartyAccountPage> GetAccountsAsync(PartyAccountQuery query)
    {
        var rows = query.Kind == PartyStatementConstants.KindSupplier
            ? await SuppliersAsync(query.Search)
            : await OwingCustomersAsync(query.Search);
        return Page(rows, query);
    }

    public async Task<PartyLedger> GetLedgerAsync(string partyId, DateTime from, DateTime to) =>
        ToLedger(await _statements.GetStatementAsync(partyId, from, to));

    public Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to) =>
        _statements.DownloadPdfAsync(partyId, from, to);

    public Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to) =>
        _statements.SendWhatsAppAsync(partyId, from, to);

    private async Task<List<PartyAccountRow>> SuppliersAsync(string search)
    {
        var rows = new List<PartyAccountRow>();
        for (var page = 1; page <= MaxSupplierPages; page++)
        {
            var batch = await _parties.GetAllAsync(page, SupplierPageSize, search.Length == 0 ? null : search);
            rows.AddRange(batch.Items.Select(p => new PartyAccountRow
            {
                PartyId = p.Id, Name = p.Name, Mobile = p.Mobile, Type = PartyStatementConstants.KindSupplier,
                Balance = p.LedgerBalance,
            }));
            if (batch.Items.Count == 0 || rows.Count >= batch.TotalCount) break;
        }
        return rows;
    }

    private async Task<List<PartyAccountRow>> OwingCustomersAsync(string search) =>
        (await _reminders.GetOverdueAsync())
        .Where(c => search.Length == 0
                    || c.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || c.Mobile.Contains(search, StringComparison.OrdinalIgnoreCase))
        .Select(c => new PartyAccountRow
        {
            PartyId = c.PartyId, Name = c.Name, Mobile = c.Mobile, Type = PartyStatementConstants.KindCustomer,
            Balance = c.Balance, LastEntryAt = c.LastEntryAt,
        })
        .ToList();

    /// <summary>Summary, filter, sort and paging the newer server does itself.</summary>
    private static PartyAccountPage Page(List<PartyAccountRow> all, PartyAccountQuery query)
    {
        var shown = all.Where(r => query.Filter switch
        {
            PartyStatementConstants.FilterDue => r.Balance > 0m,
            PartyStatementConstants.FilterAdvance => r.Balance < 0m,
            _ => true,
        });
        var sorted = query.Sort switch
        {
            PartyStatementConstants.SortBalance => shown.OrderByDescending(r => r.Balance),
            PartyStatementConstants.SortRecent => shown.OrderByDescending(r => r.LastEntryAt),
            _ => shown.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
        };
        var list = sorted.ToList();
        return new PartyAccountPage
        {
            Rows = list.Skip((query.Page - 1) * query.Limit).Take(query.Limit).ToList(),
            Summary = new PartyAccountSummary
            {
                Count = all.Count,
                DueCount = all.Count(r => r.Balance > 0m),
                Due = all.Where(r => r.Balance > 0m).Sum(r => r.Balance),
                Advance = -all.Where(r => r.Balance < 0m).Sum(r => r.Balance),
            },
            Page = query.Page,
            Limit = query.Limit,
            Total = list.Count,
            TotalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)query.Limit)),
            IsFromOlderServer = true,
        };
    }

    /// <summary>
    /// The statement's "debit" always raises what is owed. In the books a supplier's bill is a credit, so the two
    /// columns change places for a supplier.
    /// </summary>
    public static PartyLedger ToLedger(PartyStatement s)
    {
        var supplier = s.Party.Type == PartyStatementConstants.KindSupplier;
        var vouchers = s.Rows.Select(r => new LedgerVoucher
        {
            Date = r.Date.ToString(PartyStatementConstants.ApiDateFormat),
            VchType = VoucherType(r.Type, supplier),
            Particulars = r.Particulars,
            VchNo = r.RefNo,
            Debit = supplier ? r.Credit : r.Debit,
            Credit = supplier ? r.Debit : r.Credit,
            Balance = r.Balance,
            BalanceSide = PartyBalance.Side(supplier, r.Balance),
            Method = r.MethodDisplay,
            AccountName = r.AccountName,
            PaidBy = r.PaidBy,
        }).ToList();

        return new PartyLedger
        {
            Party = new PartyLedgerParty
            {
                PartyId = s.Party.PartyId, Type = s.Party.Type, Name = s.Party.Name,
                Mobile = s.Party.Mobile, Gstin = s.Party.Gstin, Address = s.Party.Address,
            },
            OpeningBalance = s.OpeningBalance,
            Vouchers = vouchers,
            Totals = new LedgerTotals
            {
                Debit = supplier ? s.Totals.Credit : s.Totals.Debit,
                Credit = supplier ? s.Totals.Debit : s.Totals.Credit,
            },
            ClosingBalance = s.ClosingBalance,
            BalanceSide = PartyBalance.Side(supplier, s.ClosingBalance),
            IsFromStatement = true,
        };
    }

    private static string VoucherType(string rowType, bool supplier) => rowType switch
    {
        PartyStatementConstants.RowInvoice => supplier ? PartyStatementConstants.VchPurchase : PartyStatementConstants.VchSales,
        PartyStatementConstants.RowPayment => supplier ? PartyStatementConstants.VchPayment : PartyStatementConstants.VchReceipt,
        PartyStatementConstants.RowReturn => supplier ? PartyStatementConstants.VchDebitNote : PartyStatementConstants.VchCreditNote,
        PartyStatementConstants.RowAdvance => PartyStatementConstants.VchAdvance,
        _ => PartyStatementConstants.RowTypeLabel(rowType),
    };
}
