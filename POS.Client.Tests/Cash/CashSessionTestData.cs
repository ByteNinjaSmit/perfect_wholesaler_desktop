using System.Net;
using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Sessions;

namespace POS.Client.Tests.Cash;

/// <summary>A cash session server in memory: it answers with the JSON shapes of the API.</summary>
internal sealed class FakeCashSessionService : ICashSessionService
{
    public Func<string?, CashSession?> OnActive { get; set; } = _ => null;
    public Func<List<CashSession>> OnList { get; set; } = () => new List<CashSession>();
    public Func<string, CashSession?> OnGetById { get; set; } = _ => null;
    public Func<string, SessionPreview?> OnPreview { get; set; } = _ => null;
    public Func<string, CashSessionFlow> OnFlow { get; set; } = _ => throw CashSessionTestData.OldServer();
    public List<string> Previews { get; } = new();

    public Task<CashSession?> GetActiveAsync(string? storeId = null) => Task.FromResult(OnActive(storeId));
    public Task<CashSession?> GetTodayAsync(string? storeId = null) => Task.FromResult<CashSession?>(null);
    public Task<CashSession?> OpenAsync(OpenSessionRequest request) => throw new NotSupportedException();

    public Task<PagedResponse<CashSession>> ListAsync(string? storeId = null, string? status = null, int page = 1,
        int limit = 30)
    {
        var rows = OnList();
        return Task.FromResult(new PagedResponse<CashSession>
        {
            Items = rows.Skip((page - 1) * limit).Take(limit).ToList(),
            TotalCount = rows.Count, Page = page, PageSize = limit,
        });
    }

    public Task<CashSession?> GetByIdAsync(string id) => Task.FromResult(OnGetById(id));

    public Task<SessionPreview?> PreviewAsync(string id)
    {
        Previews.Add(id);
        return Task.FromResult(OnPreview(id));
    }

    public Task<CashSessionFlow> GetFlowAsync(string id) => Task.FromResult(OnFlow(id));
    public Task<CashSession?> CloseAsync(string id, CloseSessionRequest request) => throw new NotSupportedException();
}

internal static class CashSessionTestData
{
    public const string LongStore = "PERFECT WHOLESALER SANGAMNER MAIN MARKET YARD BRANCH";
    public const string LongParty = "Shri Mahalaxmi Trading Company and General Stores (Sunita Balasaheb Gaikwad)";

    public static ApiException OldServer() => new("Route not found", HttpStatusCode.NotFound, null, null);

    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json)!;

    public static CashSession Session(string id = "s1", bool open = true, DateTime? openedAt = null,
        string store = LongStore)
    {
        var opened = openedAt ?? DateTime.Now.Date.AddHours(9).AddMinutes(12);
        return new CashSession
        {
            Id = id,
            Store = new PopulatedRef { Id = "st1", Name = store },
            Status = open ? "open" : "closed",
            SessionDate = opened.Date,
            OpenedAt = opened,
            OpenedBy = new UserRef { Name = "Ramesh Balasaheb Kulkarni" },
            OpeningCash = 5000m,
            ClosedAt = open ? null : opened.AddHours(12),
            ClosedBy = open ? null : new UserRef { Name = "Sunita Gaikwad" },
            ActualClosingCash = open ? 0 : 135430.50m,
            ExpectedClosingCash = open ? 0 : 135430.50m,
            OpeningDenomination = new Denomination { Notes500 = 8, Notes100 = 10, Total = 5000m },
            ClosingDenomination = open ? null : new Denomination { Notes500 = 270, Notes200 = 2, Coins = 30.50m },
        };
    }

    public static SessionPreview Preview(CashSession session) => new()
    {
        Session = session,
        Movements = new CashSessionSummary
        {
            CashSales = 800, CashReceived = 200, CashToOnlineIn = 50, CashExpenses = 100, CashGiven = 40,
            OnlineToCashIn = 30, SalaryPaid = 10,
        },
        ExpectedClosingCash = session.OpeningCash + 870,
        LinkedAccount = new LinkedAccount { Id = "a1", Name = "Cash in Hand", CurrentBalance = 5900.50m },
        BookBalance = 5900.50m,
    };

    private static readonly (string Key, string Label, bool In, string Party, string Note, decimal Amount)[] Kinds =
    {
        ("sale", "Cash sales", true, LongParty, "", 5400m),
        ("dues", "Old dues collected", true, "Sunita Balasaheb Gaikwad", "Credit bill settled later", 12500.50m),
        ("exchange_in", "Online to cash exchange", true, "Walk-in", "UPI ref 412233445566778899", 2000m),
        ("expense", "Expense", false, "Shivneri Transport Services", "Tempo hire for the delivery to Sinnar and back, with loading", 1850m),
        ("salary", "Salary", false, "Ganesh Dattatray Wagh", "December advance adjusted", 9000m),
        ("supplier", "Supplier payment", false, "Jai Bhavani Wholesale Distributors Private Limited", "", 15000m),
        ("refund", "Refund to customer", false, "Anita Deshmukh", "Sale return SR-2026-00031", 450m),
    };

    /// <summary>The flow of a session with <paramref name="count"/> movements, one of them a correction.</summary>
    public static CashSessionFlow Flow(CashSession session, int count = 25, bool warnings = true)
    {
        var lines = new List<FlowLine>();
        var running = 100000m;
        for (var i = 0; i < count; i++)
        {
            var kind = Kinds[i % Kinds.Length];
            var amount = kind.Amount + i;
            running += kind.In ? amount : -amount;
            lines.Add(new FlowLine
            {
                Id = $"l{i}", At = session.OpenedAt!.Value.AddMinutes(10 + i * 17),
                Source = kind.In ? "sale" : "expense", TypeLabel = kind.Label, TxnNo = $"{1240 + i}",
                Party = kind.Party, Note = kind.Note, Received = kind.In ? amount : 0, Paid = kind.In ? 0 : amount,
                Running = running, IsCorrection = i == 3, Superseded = i == 4,
                CreatedBy = new UserRef { Name = "Ramesh Balasaheb Kulkarni" },
            });
        }

        var groups = lines.GroupBy(l => l.TypeLabel!).Select(g => new FlowGroup
        {
            Key = Kinds.First(k => k.Label == g.Key).Key, Label = g.Key,
            Direction = g.First().Received > 0 ? "in" : "out", Count = g.Count(),
            Amount = g.Sum(l => l.Received + l.Paid),
        }).ToList();

        var cashIn = lines.Sum(l => l.Received);
        var cashOut = lines.Sum(l => l.Paid);
        var expected = 100000m + cashIn - cashOut;
        return new CashSessionFlow
        {
            Session = session,
            LinkedAccount = new LinkedAccount { Id = "a1", Name = "Cash in Hand - Sangamner counter drawer" },
            Totals = new FlowTotals
            {
                Opening = 100000m, CashIn = cashIn, CashOut = cashOut, Expected = expected,
                Counted = session.IsOpen ? null : expected - 50, Difference = session.IsOpen ? null : -50,
                BookBalance = session.IsOpen ? expected + 120.50m : null,
            },
            Groups = groups,
            Lines = lines,
            Checks = Checks(warnings),
        };
    }

    // Titles and details as cash-session.checks.ts words them: one title for ok and warn.
    public static List<FlowCheck> Checks(bool warnings) => new()
    {
        new FlowCheck
        {
            Code = "BOOK_MATCH", Level = warnings ? "warn" : "ok", Title = "Drawer matches the account balance",
            Detail = warnings
                ? "The account balance differs from the expected cash by ₹120.50. " +
                  "The opening count was accepted without updating the account."
                : "Expected cash and the account balance agree.",
            Amount = warnings ? 120.50m : 0,
        },
        new FlowCheck
        {
            Code = "UNPOSTED_CASH", Level = warnings ? "warn" : "ok", Title = "All cash is in the tally",
            Detail = warnings
                ? "₹5,850.00 of cash bills / payments has no account entry, so it is not in the expected cash."
                : "Every cash bill and payment has its entry.",
            Amount = warnings ? 5850m : 0,
            Items = warnings
                ? new List<FlowCheckItem>
                {
                    new() { RefNo = "1247", Party = LongParty, Amount = 5400m, At = DateTime.Now },
                    new() { RefNo = "SR-2026-00031", Party = "Anita Deshmukh", Amount = 450m, At = DateTime.Now },
                }
                : new List<FlowCheckItem>(),
        },
        new FlowCheck
        {
            Code = "LEDGER_DRIFT", Level = "ok", Title = "Account balance matches its entries",
            Detail = "The balance equals the opening balance plus all entries.", Amount = 0,
        },
    };

    public static SessionDetailViewModel Detail(FakeCashSessionService service, NoopExporter? exporter = null) =>
        new(service, new FakePermissions(true), exporter ?? new NoopExporter(), "s1");

    public static CashSessionViewModel Screen(FakeCashSessionService service, string? storeId = "st1") =>
        new(service, new FakeCashBankService(), new FakeStoreService(),
            new FakeAuth(new UserInfo { StoreId = storeId, StoreName = LongStore }), new FakePermissions(true),
            new NoopExporter());
}
