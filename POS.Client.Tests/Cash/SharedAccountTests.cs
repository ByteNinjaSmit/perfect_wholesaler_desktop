using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Cash;

/// <summary>A head office bank / UPI account shared with stores: who may use it, what is shown and what is sent.</summary>
public class SharedAccountTests
{
    private static Account Bank(string id, string? owner = null, params string[] sharedWith) => new()
    {
        Id = id, Type = CashEnums.AccountBank, Name = id, AccountNumber = "50100012341929",
        Store = owner == null ? null : new PopulatedRef { Id = owner, Name = owner },
        SharedStores = sharedWith.Select(s => new PopulatedRef { Id = s, Name = s.ToUpperInvariant() }).ToList(),
    };

    [Fact]
    public void A_store_may_use_its_own_and_the_accounts_shared_with_it()
    {
        Assert.True(Bank("own", "s1").IsUsableByStore("s1"));
        Assert.True(Bank("shared", null, "s1", "s2").IsUsableByStore("s1"));
        Assert.False(Bank("other", "s2").IsUsableByStore("s1"));
        Assert.False(Bank("central").IsUsableByStore("s1"));
        Assert.False(Bank("shared", null, "s2").IsUsableByStore("s1"));
        Assert.False(Bank("central").IsUsableByStore(null));
        Assert.False(Bank("central").IsUsableByStore(string.Empty));
    }

    [Theory]
    [InlineData("""{"_id":"a1","sharedStoreIds":[{"_id":"s1","name":"SANGMNER"}]}""", "s1", "SANGMNER")]
    [InlineData("""{"_id":"a1","sharedStoreIds":["s1"]}""", "s1", "")]
    public void Shared_stores_are_read_populated_or_as_bare_ids(string json, string id, string name)
    {
        var account = JsonSerializer.Deserialize<Account>(json)!;

        var store = Assert.Single(account.SharedStores);
        Assert.Equal((id, name), (store.Id, store.Name));
        Assert.True(account.IsUsableByStore("s1"));
    }

    [Theory]
    [InlineData("""{"_id":"a1"}""")]
    [InlineData("""{"_id":"a1","sharedStoreIds":[]}""")]
    [InlineData("""{"_id":"a1","sharedStoreIds":null}""")]
    [InlineData("""{"_id":"a1","sharedStoreIds":[null]}""")]
    public void An_account_without_the_field_is_not_shared(string json)
    {
        var account = JsonSerializer.Deserialize<Account>(json)!;

        Assert.Empty(account.SharedStores);
        Assert.Equal("Central (Head Office)", account.OwnerText);
    }

    [Fact]
    public void Owner_text_names_the_stores_in_the_list_details_and_export()
    {
        var account = Bank("HDFC", null, "sangmner", "akole");
        const string expected = "Central (Head Office) · also SANGMNER, AKOLE";

        Assert.Equal("Central (Head Office)", account.OwnerName);
        Assert.Equal(expected, account.OwnerText);
        Assert.Contains(RecordDetailsBuilder.ForAccount(account).Sections.SelectMany(s => s.Lines),
            l => l.Label == "Belongs to" && l.Value == expected);

        var screen = new CashBankViewModel(null!, null!, null!, null!, null!, null!, null!);
        Assert.Equal(expected, screen.ExportColumns.Single(c => c.Header == "Belongs to").Value(account));
    }

    [Fact]
    public void Picker_shows_the_name_and_under_it_type_tail_and_balance()
    {
        var account = Bank("HDFC Current");
        account.CurrentBalance = 125012m;

        Assert.Equal("HDFC Current · Central (Head Office)", account.PickerName);
        Assert.Equal("Bank · ••••1929 · Bal ₹1,25,012.00", account.PickerDetail);

        var drawer = new Account { Id = "c", Type = CashEnums.AccountCash, Name = "Cash in Hand", Store = new PopulatedRef { Id = "s1", Name = "S" } };
        Assert.Equal(("Cash in Hand", "Cash · Bal ₹0.00"), (drawer.PickerName, drawer.PickerDetail));
        drawer.BalanceHidden = true;
        Assert.Equal("Cash", drawer.PickerDetail);
    }

    [Fact]
    public void Deposit_picker_prefers_own_then_shared_then_the_rest()
    {
        var central = Bank("central");
        var shared = Bank("shared", null, "s1");
        var own = Bank("own", "s1");

        Assert.Equal("own", DepositAccountSelector.Pick(new[] { central, shared, own }, null, "s1")!.Id);
        Assert.Equal("shared", DepositAccountSelector.Pick(new[] { central, shared }, null, "s1")!.Id);
        Assert.Equal("central", DepositAccountSelector.Pick(new[] { central, shared }, "central", "s1")!.Id);
        Assert.True(DepositAccountSelector.InScope(shared, "s1"));
        Assert.True(DepositAccountSelector.InScope(shared, null));
    }

    [Fact]
    public void The_offline_cache_keeps_the_sharing()
    {
        var stored = JsonSerializer.Serialize(BillingLookupCache.CachedAccount.From(Bank("a1", null, "s1")));
        var restored = JsonSerializer.Deserialize<BillingLookupCache.CachedAccount>(stored)!.ToAccount();
        Assert.True(restored.IsUsableByStore("s1"));

        var old = JsonSerializer.Deserialize<BillingLookupCache.CachedAccount>("""{"id":"a1","type":"bank"}""")!.ToAccount();
        Assert.Empty(old.SharedStores);
    }

    private static readonly AccountOwnerOption[] Owners =
    {
        AccountOwnerOption.Central,
        AccountOwnerOption.ForStore("s1", "SANGMNER"),
        AccountOwnerOption.ForStore("s2", "AKOLE"),
    };

    [Theory]
    [InlineData(true, AccountOwnerKind.Central, "bank", true)]
    [InlineData(true, AccountOwnerKind.Warehouse, "upi", true)]
    [InlineData(true, AccountOwnerKind.Central, "cash", false)]
    [InlineData(true, AccountOwnerKind.Store, "bank", false)]
    [InlineData(false, AccountOwnerKind.Central, "bank", false)]
    public void Sharing_is_offered_to_head_office_for_its_bank_and_upi_accounts(
        bool headOffice, AccountOwnerKind owner, string type, bool offered)
    {
        var sharing = new AccountSharingViewModel(headOffice);
        sharing.Load(Owners, null);

        sharing.Update(owner, type);

        Assert.Equal(offered, sharing.IsOffered);
        // Offered: the ticks are sent, also when there are none. Else nothing is sent.
        if (offered) Assert.Empty(sharing.RequestValue()!);
        else Assert.Null(sharing.RequestValue());
    }

    [Fact]
    public void Sharing_starts_with_the_accounts_stores_ticked_and_keeps_one_missing_from_the_list()
    {
        var sharing = new AccountSharingViewModel(true);
        sharing.Load(Owners, Bank("a1", null, "s2", "gone"));
        sharing.Update(AccountOwnerKind.Central, CashEnums.AccountBank);

        Assert.Equal(new[] { ("SANGMNER", false), ("AKOLE", true), ("GONE", true) },
            sharing.Stores.Select(s => (s.Name, s.IsShared)));
        sharing.Stores[0].IsShared = true;
        Assert.Equal(new[] { "s1", "s2", "gone" }, sharing.RequestValue());
    }

    [Fact]
    public void Requests_send_the_stores_only_when_sharing_applies()
    {
        static JsonElement Json(object request) => JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web);

        Assert.False(Json(new CreateAccountRequest { Name = "A" }).TryGetProperty("sharedStoreIds", out _));
        Assert.False(Json(new UpdateAccountRequest { Name = "A" }).TryGetProperty("sharedStoreIds", out _));
        Assert.Equal(0, Json(new UpdateAccountRequest { Name = "A", SharedStoreIds = new() })
            .GetProperty("sharedStoreIds").GetArrayLength());
        Assert.Equal("s1", Json(new CreateAccountRequest { Name = "A", SharedStoreIds = new() { "s1" } })
            .GetProperty("sharedStoreIds")[0].GetString());
    }

    [Theory]
    [InlineData("s1", true)]
    [InlineData(null, false)]
    public async Task Only_a_store_user_is_kept_from_changing_a_shared_account(string? userStore, bool locked)
    {
        var cashBank = new FakeCashBankService
        {
            OnGetAccounts = (_, _) => Task.FromResult(new List<Account> { Bank("shared", null, "s1"), Bank("own", "s1") }),
        };
        var screen = new CashBankViewModel(cashBank, new FakeStoreService(),
            new WarehouseSaleReportTests.StubAuth(new UserInfo { StoreId = userStore }), new FakePermissions(),
            null!, null!, new FakeWarehouseService());

        await screen.InitCommand.ExecuteAsync(null);

        Assert.Equal(new[] { locked, false }, screen.Accounts.Select(a => a.IsChangeLocked));
    }

    [Fact]
    public void The_owner_change_audit_action_reads_as_words() =>
        Assert.Equal("Account owner changed", TextHumanizer.Humanize("ACCOUNT_OWNER_CHANGED"));
}
