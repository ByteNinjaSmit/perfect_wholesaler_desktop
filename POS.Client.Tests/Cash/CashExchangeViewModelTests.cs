using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using Xunit;
using static POS.Client.Tests.Cash.CorrectionTestData;

namespace POS.Client.Tests.Cash;

internal sealed class FakeExchangeService : ICashExchangeService
{
    public List<CreateExchangeRequest> Created { get; } = new();
    public List<(string Id, string Reason)> Cancelled { get; } = new();
    public List<CashExchangeQuery> Queries { get; } = new();
    public bool NoOnline { get; set; }
    public List<string?> AccountStores { get; } = new();
    public Func<CashExchangeSummary> OnSummary { get; set; } = () => new CashExchangeSummary();

    public Task<CashExchange?> CreateAsync(CreateExchangeRequest request)
    {
        Created.Add(request);
        return Task.FromResult<CashExchange?>(null);
    }

    public Task<PagedResponse<CashExchange>> ListAsync(CashExchangeQuery query, int page = 1, int limit = 30)
    {
        Queries.Add(query);
        return Task.FromResult(new PagedResponse<CashExchange> { PageSize = limit });
    }

    public Task<CashExchangeSummary> GetSummaryAsync(string? storeId, string? dateFrom, string? dateTo) =>
        Task.FromResult(OnSummary());

    public Task<CashExchangeAccounts> GetAccountsAsync(string? storeId)
    {
        AccountStores.Add(storeId);
        var accounts = new CashExchangeAccounts { Cash = { Account(Drawer, "Cash in Hand", "cash", 300m) } };
        if (!NoOnline)
            accounts.Online.AddRange(new[] { Account(Bank, "HDFC", "bank", 1000m), Account(Upi, "PhonePe", "upi", 100m) });
        return Task.FromResult(accounts);
    }

    public Task CancelAsync(string id, string reason)
    {
        Cancelled.Add((id, reason));
        return Task.CompletedTask;
    }

    public Task<CashExchange?> GetByIdAsync(string id) => Task.FromResult<CashExchange?>(null);
}

public class CashExchangeViewModelTests
{
    private static ExchangeFormViewModel Form(FakeExchangeService service)
    {
        var form = new ExchangeFormViewModel(service, new FakeStoreService(), isHeadOffice: false, preStore: "s1");
        form.LoadCommand.Execute(null);
        return form;
    }

    private static CashExchangeViewModel Screen(FakeExchangeService service) =>
        new(service, new FakeStoreService(), new FakeAuth(new UserInfo { StoreId = "s1" }), new FakePermissions(true),
            new NoopExporter())
        {
            Confirm = (_, _) => true,
            ShowWarning = (_, _) => { },
        };

    [Fact]
    public void Giving_cash_is_blocked_when_the_drawer_is_short()
    {
        var form = Form(new FakeExchangeService());
        Assert.Equal((Drawer, Bank), (form.SelectedCash!.Id, form.SelectedOnline!.Id)); // the first of each
        Assert.Equal("Enter the amount.", form.Problem);

        form.AmountText = "450";

        Assert.Equal((-150m, 1450m), (form.CashPreview!.After, form.OnlinePreview!.After));
        Assert.True(form.CashPreview.IsShort);
        Assert.Equal("Cash in Hand has only ₹300.00.", form.Problem);
        Assert.False(form.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cash_to_online_sends_both_accounts_and_the_mode_of_the_online_account()
    {
        var service = new FakeExchangeService();
        var form = Form(service);
        var saved = false;
        form.Saved += (_, _) => saved = !form.IsSaving;

        form.IsCashToOnline = true;
        form.SelectedOnline = form.OnlineAccounts.First(a => a.Id == Bank);
        form.AmountText = "450";
        Assert.Equal((750m, 550m), (form.CashPreview!.After, form.OnlinePreview!.After));
        await form.SaveCommand.ExecuteAsync(null);

        var request = Assert.Single(service.Created);
        Assert.Equal(("cash_to_online", "bank", Drawer, Bank, "s1"),
            (request.Direction, request.OnlineMode, request.CashAccountId, request.OnlineAccountId, request.StoreId));
        Assert.True(saved);
        var json = JsonSerializer.Serialize(request);
        Assert.DoesNotContain("null", json); // the server rejects null optional fields
    }

    [Fact]
    public void A_store_without_a_bank_account_is_told_and_cannot_save()
    {
        var form = Form(new FakeExchangeService { NoOnline = true });
        form.AmountText = "100";

        Assert.Equal("No UPI / bank account for this store. Add one in Cash & Bank.", form.MissingAccount);
        Assert.Equal(form.MissingAccount, form.Problem);
        Assert.False(form.CanSave);
    }

    [Fact]
    public void Head_office_starts_on_the_filtered_store_and_can_pick_head_office()
    {
        var service = new FakeExchangeService();
        var stores = new FakeStoreService();
        var form = new ExchangeFormViewModel(service, stores, isHeadOffice: true, preStore: null);
        form.LoadCommand.Execute(null);

        Assert.Same(form.StoreOptions[0], form.SelectedStore);
        Assert.Equal("Head Office", form.StoreOptions[^1].Name);

        form.SelectedStore = form.StoreOptions[^1];
        form.AmountText = "100";

        Assert.Null(service.AccountStores[^1]);
        Assert.Null(form.BuildRequest().StoreId);
    }

    [Fact]
    public async Task The_screen_starts_with_today_and_passes_the_filters()
    {
        var service = new FakeExchangeService();
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);
        vm.SelectedStatusFilter = vm.StatusFilters[2];

        Assert.Equal(service.Queries[0].DateFrom, service.Queries[0].DateTo);
        Assert.Equal(("s1", "cancelled"), (service.Queries[^1].StoreId, service.Queries[^1].Status));
        Assert.True(vm.List.IsEmpty);
        Assert.NotNull(vm.Summary);
    }

    [Fact]
    public async Task Totals_that_fail_are_not_shown_as_zero()
    {
        var service = new FakeExchangeService { OnSummary = () => throw new InvalidOperationException("boom") };
        var vm = Screen(service);

        await vm.InitCommand.ExecuteAsync(null);

        Assert.Null(vm.Summary);
        Assert.Contains("boom", vm.SummaryError);
    }

    [Fact]
    public async Task Cancel_needs_a_reason_and_reloads()
    {
        var service = new FakeExchangeService();
        var vm = Screen(service);
        await vm.InitCommand.ExecuteAsync(null);
        var exchange = new CashExchange { Id = "e1", Amount = 100m };

        vm.AskCancelReason = _ => "no";
        await vm.CancelExchangeCommand.ExecuteAsync(exchange);
        vm.AskCancelReason = _ => null;
        await vm.CancelExchangeCommand.ExecuteAsync(exchange);
        Assert.Empty(service.Cancelled);

        vm.AskCancelReason = _ => "Typed twice";
        var queries = service.Queries.Count;
        await vm.CancelExchangeCommand.ExecuteAsync(exchange);

        Assert.Equal(("e1", "Typed twice"), Assert.Single(service.Cancelled));
        Assert.Equal(queries + 1, service.Queries.Count);
    }

    [Fact]
    public void A_cancelled_row_reads_from_the_server_shape()
    {
        var exchange = JsonSerializer.Deserialize<CashExchange>(
            """{"_id":"e1","status":"cancelled","cashAccountId":{"_id":"a","name":"Cash in Hand"},"onlineAccountId":null,"createdBy":{"_id":"u","name":"Ravi"},"cancelReason":"Twice","amount":5}""")!;

        Assert.True(exchange.IsCancelled);
        Assert.Equal(("Cash in Hand", "—", "Ravi"), (exchange.CashAccountName, exchange.OnlineAccountName, exchange.CreatedByName));
    }
}
