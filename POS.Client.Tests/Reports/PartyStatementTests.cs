using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.ViewModels.Reports;
using Xunit;
using static POS.Client.Tests.Reports.PartyStatementFixture;

namespace POS.Client.Tests.Reports;

/// <summary>Party Statement: loading without a button, late answers, figures, permissions, actions and old servers.</summary>
[Collection(DialogHook.Collection)]
public class PartyStatementTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static FakePartyLedgers WithCustomers(params PartyAccountRow[] rows) => new()
    {
        OnAccounts = q => Task.FromResult(Page(q, rows.ToList())),
    };

    private static PartyLedger CustomerLedger(decimal opening, decimal sales, decimal received, decimal returns = 0m,
        string name = "Asha Stores", string mobile = "9000000001") => new()
    {
        Party = new PartyLedgerParty { PartyId = "c1", Type = "customer", Name = name, Mobile = mobile },
        OpeningBalance = opening,
        Vouchers =
        {
            new LedgerVoucher { VchType = "Sales", Debit = sales, SourceType = "sale", SourceId = "b1" },
            new LedgerVoucher { VchType = "Receipt", Credit = received },
            new LedgerVoucher { VchType = "Credit Note", Credit = returns },
        },
        Totals = new LedgerTotals { Debit = sales, Credit = received + returns },
        ClosingBalance = opening + sales - received - returns,
    };

    // ── Loading ────────────────────────────────────────────────
    [Fact]
    public async Task First_load_lists_every_account_and_opens_the_first_for_the_financial_year()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha Stores", "9000000001", 500m), Customer("c2", "Bharat", "", 0m));
        var vm = ViewModel(ledgers);

        await vm.InitAsync();

        var query = Assert.Single(ledgers.Queries);
        Assert.Equal(("customer", "", "all", "name", 1), (query.Kind, query.Search, query.Filter, query.Sort, query.Page));
        Assert.Equal("c1", vm.Account?.PartyId);
        Assert.Equal("c1", vm.Accounts.Selected?.PartyId);
        var load = Assert.Single(ledgers.Loads);
        Assert.Equal((StatementPeriods.FinancialYearStart(IstDateTime.Today), IstDateTime.Today), (load.From, load.To));
        Assert.Equal("2 customers", vm.Accounts.CountText);
        Assert.Equal("₹ 500.00", vm.Accounts.DueText);
    }

    [Fact]
    public async Task Filter_sort_and_search_ask_the_server_and_keep_the_open_ledger()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "9000000001", 500m));
        var vm = ViewModel(ledgers);
        await vm.InitAsync();
        ledgers.OnAccounts = q => Task.FromResult(Page(q, new List<PartyAccountRow>()));

        await vm.Accounts.SelectFilterCommand.ExecuteAsync(vm.Accounts.FilterChips[1]);
        vm.Accounts.SelectedSort = vm.Accounts.SortOptions[1];
        vm.Accounts.SearchText = " zed ";
        await vm.Accounts.SearchNowCommand.ExecuteAsync(null);

        var last = ledgers.Queries[^1];
        Assert.Equal(("zed", "due", "balance"), (last.Search, last.Filter, last.Sort));
        Assert.True(vm.Accounts.ListState.IsEmpty);
        Assert.Equal("No customers match.", vm.Accounts.ListState.EmptyText);
        Assert.Equal("c1", vm.Account?.PartyId); // searching does not close the statement on screen
        Assert.Single(ledgers.Loads);
    }

    [Fact]
    public async Task Show_more_appends_the_next_page()
    {
        var ledgers = new FakePartyLedgers
        {
            OnAccounts = q => Task.FromResult(Page(q, new List<PartyAccountRow> { Customer($"c{q.Page}", "N" + q.Page, "", 0m) }, 150)),
        };
        var vm = ViewModel(ledgers);
        await vm.InitAsync();
        Assert.True(vm.Accounts.HasMore);

        await vm.Accounts.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "c1", "c2" }, vm.Accounts.Rows.Select(r => r.PartyId));
        Assert.False(vm.Accounts.HasMore);
    }

    [Fact]
    public async Task A_late_ledger_of_another_account_is_ignored()
    {
        var slow = new TaskCompletionSource<PartyLedger>();
        var ledgers = WithCustomers(Customer("c1", "Asha", "", 1m), Customer("c2", "Bharat", "", 2m));
        ledgers.OnLedger = (id, _, _) => id == "c1" ? slow.Task : Task.FromResult(CustomerLedger(0m, 200m, 0m, name: "Bharat"));
        var vm = ViewModel(ledgers);
        var first = vm.InitAsync();

        vm.Accounts.Selected = vm.Accounts.Rows[1]; // the user clicks the second account
        slow.SetResult(CustomerLedger(0m, 999m, 0m));
        await first;

        Assert.Equal("c2", vm.Account?.PartyId);
        Assert.Equal("Bharat", vm.PartyName);
        Assert.Equal("₹ 200.00", vm.BilledText);
    }

    [Fact]
    public async Task A_late_account_list_is_ignored()
    {
        var slow = new TaskCompletionSource<PartyAccountPage>();
        var ledgers = new FakePartyLedgers
        {
            OnAccounts = q => q.Kind == "customer"
                ? slow.Task
                : Task.FromResult(Page(q, new List<PartyAccountRow> { Supplier("s1", "Mill", "", 10m) })),
        };
        var vm = ViewModel(ledgers);
        var first = vm.InitAsync();

        await vm.SelectKindCommand.ExecuteAsync(vm.KindChips[1]);
        slow.SetResult(Page(new PartyAccountQuery("customer", "", "all", "name", 1, 100),
            new List<PartyAccountRow> { Customer("c1", "Asha", "", 1m) }));
        await first;

        Assert.Equal("s1", Assert.Single(vm.Accounts.Rows).PartyId);
        Assert.Equal("s1", vm.Account?.PartyId);
    }

    [Fact]
    public async Task A_failed_ledger_shows_the_error_and_no_figures()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "", 500m));
        ledgers.OnLedger = (_, _, _) => throw new InvalidOperationException("Server is down.");
        var vm = ViewModel(ledgers);

        await vm.InitAsync();

        Assert.True(vm.LedgerState.HasError);
        Assert.Equal("Server is down.", vm.LedgerState.ErrorMessage);
        Assert.False(vm.LedgerState.IsEmpty);
        Assert.Equal(SessionMoney.Blank, vm.ClosingText);
        Assert.False(vm.HasLedger);
        Assert.False(vm.CanSettle);
    }

    [Fact]
    public async Task A_failed_list_shows_the_error_not_an_empty_list()
    {
        var ledgers = new FakePartyLedgers { OnAccounts = _ => throw new InvalidOperationException("No network.") };
        var vm = ViewModel(ledgers);

        await vm.InitAsync();

        Assert.Equal("No network.", vm.Accounts.ListState.ErrorMessage);
        Assert.False(vm.Accounts.ListState.IsEmpty);
        Assert.Equal(string.Empty, vm.Accounts.DueText);
        Assert.False(vm.HasAccount);
    }

    // ── Period ─────────────────────────────────────────────────
    [Theory]
    [InlineData("month", "2027-02-01", "2027-02-10")]
    [InlineData("lastMonth", "2027-01-01", "2027-01-31")]
    [InlineData("fy", "2026-04-01", "2027-02-10")]
    [InlineData("all", "2000-01-01", "2027-02-10")]
    public void Period_chips_resolve_to_dates(string chip, string from, string to)
    {
        var range = StatementPeriods.Resolve(chip, new DateTime(2027, 2, 10));
        Assert.Equal((DateTime.Parse(from), DateTime.Parse(to)), range);
    }

    [Fact]
    public async Task A_chip_or_a_typed_date_reloads_and_a_wrong_range_is_explained()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "", 1m));
        var vm = ViewModel(ledgers);
        await vm.InitAsync();

        await vm.SelectPeriodCommand.ExecuteAsync(vm.PeriodChips[3]);
        Assert.Equal(PartyStatementConstants.AllFrom, ledgers.Loads[^1].From);
        Assert.True(vm.PeriodChips[3].IsActive);

        vm.DateFrom = IstDateTime.Today.AddDays(-3);
        Assert.Equal(IstDateTime.Today.AddDays(-3), ledgers.Loads[^1].From);
        Assert.DoesNotContain(vm.PeriodChips, c => c.IsActive);

        var loads = ledgers.Loads.Count;
        vm.DateFrom = IstDateTime.Today.AddDays(1);
        Assert.Equal(loads, ledgers.Loads.Count);
        Assert.Equal(PartyStatementViewModel.RangeOrderMessage, vm.LedgerState.ErrorMessage);
        Assert.False(vm.HasLedger);
    }

    // ── Figures ────────────────────────────────────────────────
    [Fact]
    public async Task Customer_tiles_add_up_and_say_who_owes()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha Stores", "9000000001", 1200m));
        ledgers.OnLedger = (_, _, _) => Task.FromResult(CustomerLedger(1000m, 900m, 600m, 100m));
        var vm = ViewModel(ledgers);
        await vm.InitAsync();

        Assert.Equal("₹ 1,000.00 Dr", vm.OpeningText);
        Assert.Equal("₹ 900.00", vm.BilledText);
        Assert.Equal("1 bill", vm.BilledNote);
        Assert.Equal("₹ 700.00", vm.SettledText);
        Assert.Equal("Includes returns ₹ 100", vm.SettledNote);
        Assert.Equal("₹ 1,200.00 Dr", vm.ClosingText);
        Assert.Equal("Customer owes us", vm.ClosingWords);
    }

    [Fact]
    public async Task Supplier_is_shown_as_in_the_books()
    {
        var ledgers = new FakePartyLedgers
        {
            OnAccounts = q => Task.FromResult(Page(q, q.Kind == "supplier"
                ? new List<PartyAccountRow> { Supplier("s1", "Mill", "", 2988090m) }
                : new List<PartyAccountRow>())),
            OnLedger = (_, _, _) => Task.FromResult(new PartyLedger
            {
                Party = new PartyLedgerParty { PartyId = "s1", Type = "supplier", Name = "Mill" },
                OpeningBalance = 3328748m,
                Totals = new LedgerTotals { Debit = 340658m, Credit = 0m },
                ClosingBalance = 2988090m,
            }),
        };
        var vm = ViewModel(ledgers);
        await vm.InitAsync();
        await vm.SelectKindCommand.ExecuteAsync(vm.KindChips[1]);

        Assert.Equal("₹ 33,28,748.00 Cr", vm.OpeningText);
        Assert.Equal("₹ 0.00", vm.BilledText);
        Assert.Equal("₹ 3,40,658.00", vm.SettledText);
        Assert.Equal("Paid", vm.SettledCaption);
        Assert.Equal("₹ 29,88,090.00 Cr", vm.ClosingText);
        Assert.Equal("We owe the supplier", vm.ClosingWords);
        Assert.Equal("To pay (1)", vm.Accounts.DueCaption);
        Assert.Equal("₹ 29,88,090.00 Cr", vm.Accounts.Rows[0].BalanceText);
    }

    [Theory]
    [InlineData(false, 10, "Dr", "Customer owes us")]
    [InlineData(false, -10, "Cr", "Advance from the customer")]
    [InlineData(true, 10, "Cr", "We owe the supplier")]
    [InlineData(true, -10, "Dr", "Advance paid to the supplier")]
    [InlineData(true, 0, "", "Nothing due")]
    public void Balance_side_and_words(bool supplier, int balance, string side, string words)
    {
        Assert.Equal(side, PartyBalance.Side(supplier, balance));
        Assert.Equal(words, PartyBalance.Words(supplier, balance));
    }

    // ── Permissions and actions ────────────────────────────────
    [Fact]
    public async Task Without_update_or_supplier_access_the_money_and_message_actions_are_off()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "9000000001", 500m));
        ledgers.OnLedger = (_, _, _) => Task.FromResult(CustomerLedger(0m, 500m, 0m));
        var vm = ViewModel(ledgers, new FakePermissions(false, AppModules.Parties + "-none"));
        vm.PreselectSupplier("s9", "Hidden", "");
        await vm.InitAsync();

        Assert.False(vm.ShowKindSwitch);
        Assert.False(vm.IsSupplier);
        Assert.Equal("c1", vm.Account?.PartyId);
        Assert.False(vm.CanSettle);
        Assert.False(vm.CanRemind);
        Assert.False(vm.CanSendWhatsApp);
        Assert.False(vm.CanReturnGoods);
        Assert.False(vm.CanExport);
    }

    [Fact]
    public async Task Message_shows_only_while_a_window_is_attached_and_gets_name_mobile_and_due()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha Stores", "9000000001", 500m));
        ledgers.OnLedger = (_, _, _) => Task.FromResult(CustomerLedger(0m, 500m, 0m));
        var vm = ViewModel(ledgers);
        await vm.InitAsync();
        Assert.False(vm.CanMessage);

        PartyMessageRequest? asked = null;
        void Handler(PartyMessageRequest r) => asked = r;
        vm.MessageRequested += Handler;
        Assert.True(vm.CanMessage);
        vm.MessageCommand.Execute(null);

        Assert.Equal(new PartyMessageRequest("Asha Stores", "9000000001", 500m), asked);
        vm.MessageRequested -= Handler;
        Assert.False(vm.CanMessage);
    }

    [Fact]
    public async Task A_reminder_is_sent_for_a_customer_who_owes_and_the_real_result_is_shown()
    {
        const string name = "Reminder Test Traders";
        var messages = new List<string>();
        var previous = DialogService.Interceptor;
        DialogService.Interceptor = (message, title) =>
        {
            if (!message.Contains(name)) return previous?.Invoke(message, title) ?? false;
            messages.Add(message);
            return true;
        };
        try
        {
            var reminders = new DryRunReminders();
            var ledgers = WithCustomers(Customer("c1", name, "9000000001", 500m));
            ledgers.OnLedger = (_, _, _) => Task.FromResult(CustomerLedger(0m, 500m, 0m, name: name));
            var vm = ViewModel(ledgers, reminders: reminders);
            await vm.InitAsync();

            await vm.RemindCommand.ExecuteAsync(null);
            await vm.SendWhatsAppCommand.ExecuteAsync(null);

            Assert.Equal("c1", Assert.Single(reminders.Sent));
            Assert.Equal("c1", Assert.Single(ledgers.Sent));
            Assert.Contains(messages, m => m.Contains("Dry run"));
            Assert.Contains(messages, m => m.StartsWith("Statement sent to"));
        }
        finally { DialogService.Interceptor = previous; }
    }

    private sealed class DryRunReminders : IPaymentReminderService
    {
        public List<string> Sent { get; } = new();
        public Task<SendReminderResult> SendAsync(string partyId)
        {
            Sent.Add(partyId);
            return Task.FromResult(new SendReminderResult { DryRun = true });
        }
        public Task<List<OverdueCustomer>> GetOverdueAsync(decimal? minAmount = null, int? minDays = null) => throw new NotSupportedException();
        public Task<SendBulkRemindersResult> SendBulkAsync(SendBulkRemindersRequest request) => throw new NotSupportedException();
        public Task<PaymentReminderHistoryPage> GetHistoryAsync(string? partyId = null, int page = 1, int limit = 30) => throw new NotSupportedException();
    }

    [Fact]
    public async Task A_deep_link_outside_the_first_page_is_put_on_top_and_opened()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "9000000001", 1m));
        var vm = ViewModel(ledgers);
        vm.PreselectCustomer("c77", "Far Away", "9000000077");

        await vm.InitAsync();

        Assert.Equal(new[] { "c77", "c1" }, vm.Accounts.Rows.Select(r => r.PartyId));
        Assert.Equal("c77", vm.Account?.PartyId);
        Assert.Equal("c77", Assert.Single(ledgers.Loads).Party);
    }

    [Fact]
    public async Task A_deep_link_by_an_old_customer_id_opens_the_row_of_that_mobile()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha", "9000000001", 1m));
        var vm = ViewModel(ledgers);
        vm.PreselectCustomer("older-id", "Asha", "9000000001");

        await vm.InitAsync();

        Assert.Equal("c1", vm.Account?.PartyId);
        Assert.Single(vm.Accounts.Rows);
    }

    // ── Bills and Excel ────────────────────────────────────────
    [Fact]
    public async Task Double_click_loads_the_bill_by_source_and_skips_money_lines()
    {
        var asked = new List<string>();
        var sales = CreditStub.Of<ISalesService>((method, args) =>
        {
            asked.Add($"{method}:{args[0]}");
            return Task.FromResult<SaleDetail?>(new SaleDetail { Id = "b1" });
        });
        var permissions = new FakePermissions(true);
        var bills = new LedgerBillLoader(sales, CreditStub.Of<IPurchaseService>(), CreditStub.Of<IPurchaseReturnService>(), permissions);
        var vm = ViewModel(WithCustomers(), permissions, bills: bills);
        LedgerBillRequest? shown = null;
        vm.BillViewRequested += r => shown = r;

        await vm.OpenBillCommand.ExecuteAsync(new LedgerVoucher { VchType = "Receipt", SourceType = "payment", SourceId = "p1" });
        await vm.OpenBillCommand.ExecuteAsync(new LedgerItem { Name = "Shirt" });
        Assert.Empty(asked);

        await vm.OpenBillCommand.ExecuteAsync(new LedgerVoucher { SourceType = "sale", SourceId = "b1" });
        Assert.Equal("GetDetailAsync:b1", Assert.Single(asked));
        Assert.Equal("b1", Assert.IsType<SaleBillRequest>(shown).Sale.Id);
    }

    [Theory]
    [InlineData("sale", AppModules.Sales, true)]
    [InlineData("purchase", AppModules.Purchases, false)] // suppliers are head office only
    [InlineData("sale_return", AppModules.Returns, true)]
    public void A_bill_opens_only_with_its_own_permission(string source, string module, bool allowed)
    {
        var loader = new LedgerBillLoader(null!, null!, null!, new FakePermissions(false, module));
        Assert.Equal(allowed, loader.MayOpen(new LedgerVoucher { SourceType = source, SourceId = "x" }));
    }

    [Fact]
    public async Task Excel_keeps_the_lines_of_the_account_it_was_started_for()
    {
        var ledgers = WithCustomers(Customer("c1", "Asha Stores", "", 1m));
        ledgers.OnLedger = (_, _, _) => Task.FromResult(CustomerLedger(0m, 500m, 100m));
        var vm = ViewModel(ledgers);
        await vm.InitAsync();

        vm.BeginExport();
        vm.Vouchers.Clear();
        var page = await vm.FetchExportPageAsync(1, 100, default);

        Assert.Equal(3, page.TotalCount);
        Assert.Equal("Statement of Account - Asha Stores", vm.ExportTitle);
        Assert.Contains(vm.ExportFilterSummary(), f => f.Item1 == "Closing Balance" && f.Item2.Contains("400.00"));
    }

    // ── Server contract and older servers ──────────────────────
    private sealed class Routes : HttpMessageHandler
    {
        public List<string> Asked { get; } = new();
        public Func<string, (HttpStatusCode, string)> Answer { get; init; } = _ => (HttpStatusCode.NotFound, "{}");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.PathAndQuery.TrimStart('/');
            Asked.Add(path);
            var (status, body) = Answer(path);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static PartyLedgerService Service(Routes routes, IPartyStatementService statements, IPaymentReminderService reminders) =>
        new(CreditStub.Of<IHttpClientFactory>((_, _) => new HttpClient(routes) { BaseAddress = new Uri("http://test/") }),
            new LegacyPartyLedger(statements, new FakePartyList(), reminders));

    [Fact]
    public async Task Accounts_and_ledger_follow_the_server_contract()
    {
        var routes = new Routes
        {
            Answer = path => (HttpStatusCode.OK, path.StartsWith("ledger/accounts")
                ? """
                  { "success": true, "data": { "rows": [ { "partyId": "c1", "name": "Asha", "type": "customer", "mobile": "9000000001",
                      "balance": 517.5, "billCount": 2, "totalBilled": 900, "lastEntryAt": "2026-11-25T10:00:00Z" } ],
                    "summary": { "count": 1, "dueCount": 1, "due": 517.5, "advance": 0 }, "page": 1, "limit": 100, "total": 1, "totalPages": 1 } }
                  """
                : """
                  { "success": true, "data": { "party": { "partyId": "c1", "type": "customer", "name": "Asha", "group": "Customer",
                      "mobile": "9000000001", "gstin": "", "address": "Main road" },
                    "period": { "from": "2026-04-01", "to": "2026-12-31" }, "openingBalance": 100, "balanceSide": "Dr",
                    "vouchers": [ { "date": "2026-11-25", "vchType": "Receipt", "particulars": "Payment received", "vchNo": 42, "refNo": "",
                        "debit": 0, "credit": 40, "balance": 60, "balanceSide": "Dr", "method": "upi", "accountName": "HDFC",
                        "paidBy": "Asha", "sourceType": "payment", "sourceId": "p1" } ],
                    "totals": { "debit": 0, "credit": 40 }, "closingBalance": 60 } }
                  """),
        };
        var service = Service(routes, new FakePartyStatements(), new FakeReminders());

        var page = await service.GetAccountsAsync(new PartyAccountQuery("customer", "as", "due", "balance", 1, 100));
        var ledger = await service.GetLedgerAsync("c1", new DateTime(2026, 4, 1), new DateTime(2026, 12, 31));

        Assert.Equal("ledger/accounts?kind=customer&search=as&filter=due&sort=balance&page=1&limit=100", routes.Asked[0]);
        Assert.Equal("ledger/parties/c1/ledger?from=2026-04-01&to=2026-12-31", routes.Asked[1]);
        Assert.Equal("₹ 517.50 Dr", page.Rows.Single().BalanceText);
        var line = ledger.Vouchers.Single();
        Assert.Equal(("42", "60.00 Dr", "UPI · HDFC · by Asha"), (line.VchNo, line.BalanceText, line.PaymentNote));
        Assert.False(ledger.IsFromStatement);
    }

    [Fact]
    public async Task An_older_server_is_read_through_the_statement_and_reminder_endpoints()
    {
        var statements = new FakePartyStatements
        {
            Result = new PartyStatement
            {
                Party = new PartyStatementParty { PartyId = "s1", Name = "Mill", Type = "supplier" },
                OpeningBalance = 100m,
                Rows =
                {
                    new PartyStatementRow { Type = "invoice", RefNo = "P-1", Debit = 50m, Balance = 150m },
                    new PartyStatementRow { Type = "payment", Credit = 30m, Balance = 120m, Method = "Bank" },
                },
                Totals = new PartyStatementTotals { Debit = 50m, Credit = 30m },
                ClosingBalance = 120m,
            },
        };
        var service = Service(new Routes(), statements, new FakeReminders());

        var page = await service.GetAccountsAsync(new PartyAccountQuery("customer", "", "all", "name", 1, 100));
        var ledger = await service.GetLedgerAsync("s1", new DateTime(2026, 4, 1), new DateTime(2026, 12, 31));

        Assert.True(page.IsFromOlderServer);
        Assert.True(ledger.IsFromStatement);
        Assert.Equal(new[] { ("Purchase", 0m, 50m), ("Payment", 30m, 0m) },
            ledger.Vouchers.Select(v => (v.VchType, v.Debit, v.Credit)));
        Assert.Equal((30m, 50m, 120m, "Cr"), (ledger.Totals.Debit, ledger.Totals.Credit, ledger.ClosingBalance, ledger.BalanceSide));
    }

    [Fact]
    public async Task A_server_error_is_shown_not_replaced_by_old_data()
    {
        var statements = new FakePartyStatements();
        var routes = new Routes { Answer = _ => (HttpStatusCode.InternalServerError, """{ "success": false, "message": "Database is busy" }""") };
        var service = Service(routes, statements, new FakeReminders());

        var error = await Assert.ThrowsAsync<ApiException>(
            () => service.GetLedgerAsync("c1", new DateTime(2026, 4, 1), new DateTime(2026, 12, 31)));

        Assert.Equal("Database is busy", error.Message);
        Assert.Empty(statements.Loads);
    }
}
