using System.Net;
using System.Net.Http;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Devices;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Cash;

/// <summary>Central, warehouse and store accounts: labels, list filters and what is sent to the server.</summary>
public class AccountOwnerTests
{
    private const string Privacy = "Central (Head Office)";

    private static Account Drawer(string? store = null, string? warehouse = null) => new()
    {
        Id = "a1", Type = CashEnums.AccountCash, Name = "Cash in Hand",
        Store = store == null ? null : new PopulatedRef { Id = "s1", Name = store },
        Warehouse = warehouse == null ? null : new PopulatedRef { Id = "w1", Name = warehouse },
    };

    [Fact]
    public void Labels_name_the_owner()
    {
        Assert.Equal(Privacy, Drawer().StoreName);
        Assert.Equal(Privacy, Drawer().ScopeText);
        Assert.Equal("Godown", Drawer(warehouse: "Godown").StoreName);
        Assert.Equal("Sangamner", Drawer(store: "Sangamner").StoreName);

        Assert.Equal($"Cash in Hand · {Privacy}", Drawer().DisplayName);
        Assert.Equal("Cash in Hand · Godown", Drawer(warehouse: "Godown").DisplayName);
        Assert.Equal("Cash in Hand", Drawer(store: "Sangamner").DisplayName);
        Assert.Equal("Cash in Hand · Sangamner", Drawer(store: "Sangamner").LabelWithOwner);
        Assert.Equal($"Cash in Hand · {Privacy}", Drawer().LabelWithOwner);
        // A pseudo entry such as "Auto (by payment mode)" belongs to nobody.
        Assert.Equal("Auto", new Account { Name = "Auto" }.LabelWithOwner);
    }

    [Fact]
    public void Warehouse_is_read_from_a_populated_or_bare_id()
    {
        var populated = JsonSerializer.Deserialize<Account>(
            """{"_id":"a1","storeId":null,"warehouseId":{"_id":"w1","name":"Godown"}}""")!;
        var bare = JsonSerializer.Deserialize<Account>("""{"_id":"a1","warehouseId":"w1"}""")!;
        var old = JsonSerializer.Deserialize<Account>("""{"_id":"a1","storeId":null}""")!;

        Assert.Equal((AccountOwnerKind.Warehouse, "Godown"), (populated.OwnerKind, populated.OwnerName));
        Assert.Equal((AccountOwnerKind.Warehouse, "Warehouse"), (bare.OwnerKind, bare.OwnerName));
        Assert.Equal(AccountOwnerKind.Central, old.OwnerKind);
    }

    [Fact]
    public void Picker_lists_central_the_warehouse_and_each_store_and_keeps_the_current_owner()
    {
        var options = AccountOwnerOptions.Build(
            new Warehouse { Id = "w1", Name = "Godown" }, new[] { new Store { Id = "s1", Name = "Sangamner" } });
        Assert.Equal(new[] { Privacy, "Godown", "Sangamner" }, options.Select(o => o.Name));

        Assert.Equal("Godown", AccountOwnerOptions.Select(options, AccountOwnerOption.Of(Drawer(warehouse: "x"))).Name);
        Assert.Same(options[0], AccountOwnerOptions.Select(options, AccountOwnerOption.All));
        // An owner that did not load is added rather than silently becoming central.
        var closed = AccountOwnerOptions.Select(options, AccountOwnerOption.ForStore("s9", "Closed store"));
        Assert.Equal("s9", closed.StoreId);
        Assert.Contains(closed, options);
    }

    [Theory]
    [InlineData("all", "cash-bank/accounts?isActive=true", "cash-bank/summary")]
    [InlineData("central", "cash-bank/accounts?isActive=true&owner=central", "cash-bank/summary?owner=central")]
    [InlineData("warehouse", "cash-bank/accounts?isActive=true&owner=warehouse", "cash-bank/summary?owner=warehouse")]
    [InlineData("store", "cash-bank/accounts?isActive=true&storeId=s1&strict=true", "cash-bank/summary?storeId=s1&strict=true")]
    public async Task Each_choice_filters_the_list_and_the_totals(string choice, string list, string summary)
    {
        var option = choice switch
        {
            "central" => AccountOwnerOption.Central,
            "warehouse" => AccountOwnerOption.ForWarehouse("w1", "Godown"),
            "store" => AccountOwnerOption.ForStore("s1", "Sangamner"),
            _ => AccountOwnerOption.All,
        };
        var urls = new List<string>();
        var service = new CashBankService(new StubFactory(new StubHandler(request =>
        {
            urls.Add(request.RequestUri!.PathAndQuery.TrimStart('/'));
            return (HttpStatusCode.OK, """{"success":true}""");
        })));

        await service.ListAccountsAsync(option.ToFilter());
        await service.GetSummaryAsync(option.ToFilter());

        Assert.Equal(new[] { list, summary }, urls);
    }

    [Fact]
    public void Requests_carry_the_owner_and_moving_to_central_sends_nulls()
    {
        static JsonElement Json(object request) => JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web);

        var central = Json(new CreateAccountRequest { Name = "A" });
        Assert.False(central.TryGetProperty("storeId", out _));
        Assert.False(central.TryGetProperty("warehouseId", out _));
        var warehouse = Json(new CreateAccountRequest { Name = "A", WarehouseId = "w1" });
        Assert.Equal("w1", warehouse.GetProperty("warehouseId").GetString());
        Assert.False(warehouse.TryGetProperty("storeId", out _));
        Assert.Equal("s1", Json(new CreateAccountRequest { Name = "A", StoreId = "s1" }).GetProperty("storeId").GetString());

        var toCentral = Json(new UpdateAccountRequest { Name = "A" });
        Assert.Equal(JsonValueKind.Null, toCentral.GetProperty("storeId").ValueKind);
        Assert.Equal(JsonValueKind.Null, toCentral.GetProperty("warehouseId").ValueKind);
        var toWarehouse = Json(new UpdateAccountRequest { Name = "A", WarehouseId = "w1" });
        Assert.Equal(JsonValueKind.Null, toWarehouse.GetProperty("storeId").ValueKind);
        Assert.Equal("w1", toWarehouse.GetProperty("warehouseId").GetString());
    }

    private static CashBankViewModel Screen(FakeCashBankService cashBank, UserInfo user, FakeWarehouseService warehouses,
        FakeStoreService stores) =>
        new(cashBank, stores, new WarehouseSaleReportTests.StubAuth(user), new FakePermissions(), null!, null!, warehouses);

    [Fact]
    public async Task Head_office_gets_the_owner_options_and_filters_by_them()
    {
        var cashBank = new FakeCashBankService();
        var screen = Screen(cashBank, new UserInfo(),
            new FakeWarehouseService { OnGet = _ => Task.FromResult<Warehouse?>(new Warehouse { Id = "w1", Name = "Godown" }) },
            new FakeStoreService { OnGetAll = _ => Task.FromResult(new List<Store> { new() { Id = "s1", Name = "Sangamner" } }) });

        await screen.InitCommand.ExecuteAsync(null);
        screen.SelectedStore = screen.Stores[1];
        screen.SelectedStore = screen.Stores[3];

        Assert.Equal(new[] { "All (Stores + Central)", Privacy, "Godown", "Sangamner" }, screen.Stores.Select(o => o.Name));
        var expected = new[]
        {
            new AccountListFilter(),
            new AccountListFilter(Owner: CashEnums.OwnerCentral),
            new AccountListFilter(StoreId: "s1", StrictStore: true),
        };
        Assert.Equal(expected, cashBank.ListFilters);
        Assert.Equal(expected, cashBank.SummaryFilters);
    }

    [Fact]
    public async Task Store_user_has_no_owner_options()
    {
        var cashBank = new FakeCashBankService();
        var stores = new FakeStoreService();
        var screen = Screen(cashBank, new UserInfo { StoreId = "s1", StoreName = "Sangamner" }, new FakeWarehouseService(), stores);

        await screen.InitCommand.ExecuteAsync(null);

        Assert.False(screen.IsSuperAdmin);
        Assert.Empty(screen.Stores);
        Assert.Equal(0, stores.Calls);
        Assert.Equal(new AccountListFilter("s1"), Assert.Single(cashBank.ListFilters));
    }
}
