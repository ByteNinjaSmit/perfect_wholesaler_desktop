using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Tests.Reports;

internal sealed class FakePartyLedgers : IPartyLedgerService
{
    public List<PartyAccountQuery> Queries { get; } = new();
    public List<(string Party, DateTime From, DateTime To)> Loads { get; } = new();
    public List<string> Sent { get; } = new();

    public Func<PartyAccountQuery, Task<PartyAccountPage>> OnAccounts { get; set; } =
        q => Task.FromResult(PartyStatementFixture.Page(q, new List<PartyAccountRow>()));
    public Func<string, DateTime, DateTime, Task<PartyLedger>> OnLedger { get; set; } =
        (id, _, _) => Task.FromResult(new PartyLedger
        {
            Party = new PartyLedgerParty
            {
                PartyId = id,
                Type = id.StartsWith('s') ? PartyStatementConstants.KindSupplier : PartyStatementConstants.KindCustomer,
            },
        });

    public Task<PartyAccountPage> GetAccountsAsync(PartyAccountQuery query)
    {
        Queries.Add(query);
        return OnAccounts(query);
    }

    public Task<PartyLedger> GetLedgerAsync(string partyId, DateTime from, DateTime to)
    {
        Loads.Add((partyId, from, to));
        return OnLedger(partyId, from, to);
    }

    public Task<byte[]> DownloadPdfAsync(string partyId, DateTime from, DateTime to) => Task.FromResult(new byte[] { 1 });

    public Task<PartyStatementWhatsAppResult> SendWhatsAppAsync(string partyId, DateTime from, DateTime to)
    {
        Sent.Add(partyId);
        return Task.FromResult(new PartyStatementWhatsAppResult { Sent = true });
    }
}

internal static class PartyStatementFixture
{
    public static PartyAccountRow Customer(string id, string name, string mobile, decimal balance) => new()
    {
        PartyId = id, Name = name, Mobile = mobile, Balance = balance, Type = PartyStatementConstants.KindCustomer,
    };

    public static PartyAccountRow Supplier(string id, string name, string mobile, decimal balance) => new()
    {
        PartyId = id, Name = name, Mobile = mobile, Balance = balance, Type = PartyStatementConstants.KindSupplier,
    };

    public static PartyAccountPage Page(PartyAccountQuery query, List<PartyAccountRow> rows, int? total = null) => new()
    {
        Rows = rows,
        Summary = new PartyAccountSummary
        {
            Count = total ?? rows.Count,
            DueCount = rows.Count(r => r.Balance > 0),
            Due = rows.Where(r => r.Balance > 0).Sum(r => r.Balance),
            Advance = -rows.Where(r => r.Balance < 0).Sum(r => r.Balance),
        },
        Page = query.Page,
        Limit = query.Limit,
        Total = total ?? rows.Count,
        TotalPages = Math.Max(1, (int)Math.Ceiling((total ?? rows.Count) / (double)query.Limit)),
    };

    /// <summary>A view model over fakes. A super admin may do everything; pass modules for anyone else.</summary>
    public static PartyStatementViewModel ViewModel(
        IPartyLedgerService ledgers,
        IPermissionService? permissions = null,
        IPaymentReminderService? reminders = null,
        LedgerBillLoader? bills = null,
        INavigationService? navigation = null)
    {
        permissions ??= new FakePermissions(true);
        return new PartyStatementViewModel(ledgers, new FakePartyStatements(), reminders ?? new FakeReminders(),
            permissions, new FakeAuth(new UserInfo { Username = "u" }), new FakeCashBankService(),
            navigation ?? new FakeNav(), new NoopExporter(),
            bills ?? new LedgerBillLoader(CreditStub.Of<ISalesService>(), CreditStub.Of<IPurchaseService>(),
                CreditStub.Of<IPurchaseReturnService>(), permissions));
    }
}
