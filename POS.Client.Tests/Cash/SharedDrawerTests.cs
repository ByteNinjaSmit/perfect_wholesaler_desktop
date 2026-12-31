using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Billing;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Cash;

/// <summary>A store's cash drawer that head office and the warehouse use too.</summary>
public class SharedDrawerTests
{
    private static Account Drawer(string id, string? owner = null, bool headOffice = false) => new()
    {
        Id = id, Type = CashEnums.AccountCash, Name = "Cash in Hand", IsActive = true, UsedByHeadOffice = headOffice,
        Store = owner == null ? null : new PopulatedRef { Id = owner, Name = owner.ToUpperInvariant() },
    };

    [Fact]
    public void Head_office_may_use_accounts_no_store_owns_and_shared_drawers()
    {
        var warehouse = Drawer("w");
        warehouse.Warehouse = new PopulatedRef { Id = "wh", Name = "Main Warehouse" };

        Assert.True(Drawer("central").IsHeadOfficeAccount);
        Assert.True(warehouse.IsHeadOfficeAccount);
        Assert.True(Drawer("shared", "sangmner", true).IsHeadOfficeAccount);
        Assert.False(Drawer("own", "sangmner").IsHeadOfficeAccount);
        Assert.True(SaleBillingProfile.IsCompanyAccount(Drawer("shared", "sangmner", true)));
        Assert.False(SaleBillingProfile.IsCompanyAccount(Drawer("own", "sangmner")));
        // Other stores never get it.
        Assert.False(Drawer("shared", "sangmner", true).IsUsableByStore("akole"));
    }

    [Theory]
    [InlineData("""{"_id":"a1","usedByHeadOffice":true}""", true)]
    [InlineData("""{"_id":"a1","usedByHeadOffice":false}""", false)]
    [InlineData("""{"_id":"a1"}""", false)]
    public void The_flag_is_read_and_absent_means_no(string json, bool expected) =>
        Assert.Equal(expected, JsonSerializer.Deserialize<Account>(json)!.UsedByHeadOffice);

    [Fact]
    public void A_shared_drawer_says_whose_it_is_and_who_else_uses_it()
    {
        var shared = Drawer("d", "sangmner", true);
        var own = Drawer("o", "sangmner");

        Assert.Equal("SANGMNER · also Central (Head Office)", shared.OwnerText);
        Assert.Equal("Cash in Hand · SANGMNER", shared.PickerName);
        Assert.Equal("Cash in Hand · SANGMNER", shared.DisplayName);
        Assert.Equal("Cash in Hand · SANGMNER", shared.LabelWithOwner);
        Assert.Equal("SANGMNER", own.OwnerText);
        Assert.Equal("Cash in Hand", own.PickerName);
        Assert.Equal("Cash in Hand", own.DisplayName);
    }

    [Fact]
    public void Head_office_pickers_start_on_the_shared_drawer()
    {
        var central = Drawer("central");
        central.IsSystem = true;
        var shared = Drawer("shared", "sangmner", true);
        var list = new List<Account> { central, Drawer("own", "akole"), shared };

        Assert.Equal("shared", DepositAccountSelector.Pick(list, null, null)!.Id);
        // What head office used last still wins; another store's drawer never counts.
        Assert.Equal("central", DepositAccountSelector.Pick(list, "central", null)!.Id);
        Assert.Equal("shared", DepositAccountSelector.Pick(list, "own", null)!.Id);
        Assert.False(DepositAccountSelector.InScope(shared, "akole"));
        Assert.True(DepositAccountSelector.InScope(shared, "sangmner"));
    }

    [Fact]
    public void The_offline_cache_keeps_the_flag()
    {
        var cached = BillingLookupCache.CachedAccount.From(Drawer("d", "sangmner", true));
        var restored = JsonSerializer.Deserialize<BillingLookupCache.CachedAccount>(JsonSerializer.Serialize(cached))!;

        Assert.True(restored.ToAccount().IsHeadOfficeAccount);
    }

    [Theory]
    [InlineData(true, AccountOwnerKind.Store, CashEnums.AccountCash, true)]
    [InlineData(false, AccountOwnerKind.Store, CashEnums.AccountCash, false)]
    [InlineData(true, AccountOwnerKind.Store, CashEnums.AccountBank, false)]
    [InlineData(true, AccountOwnerKind.Central, CashEnums.AccountCash, false)]
    [InlineData(true, AccountOwnerKind.Warehouse, CashEnums.AccountCash, false)]
    public void The_tick_box_is_for_head_office_on_a_stores_cash_account(
        bool headOffice, AccountOwnerKind owner, string type, bool offered)
    {
        var sharing = new AccountSharingViewModel(headOffice);
        sharing.Load(Array.Empty<AccountOwnerOption>(), null);
        sharing.Update(owner, type, owner == AccountOwnerKind.Store ? "s1" : null);

        Assert.Equal(offered, sharing.IsDrawerOffered);
        Assert.Equal(offered ? false : null, sharing.DrawerRequestValue());
    }

    [Fact]
    public void The_tick_starts_as_saved_and_does_not_follow_the_account_to_another_store()
    {
        var sharing = new AccountSharingViewModel(true);
        sharing.Load(Array.Empty<AccountOwnerOption>(), Drawer("d", "s1", true));
        sharing.Update(null, CashEnums.AccountCash);          // owner list not there yet
        sharing.Update(AccountOwnerKind.Store, CashEnums.AccountCash, "s1");
        Assert.True(sharing.DrawerRequestValue());

        sharing.Update(AccountOwnerKind.Store, CashEnums.AccountCash, "s2");
        Assert.False(sharing.DrawerRequestValue());
        sharing.Update(AccountOwnerKind.Store, CashEnums.AccountCash, "s1");
        Assert.True(sharing.DrawerRequestValue());

        sharing.UsedByHeadOffice = false;                      // head office turns it off
        sharing.Update(AccountOwnerKind.Store, CashEnums.AccountCash, "s1");
        Assert.False(sharing.DrawerRequestValue());
    }

    [Fact]
    public void An_inactive_account_is_not_offered()
    {
        var closed = Drawer("d", "s1");
        closed.IsActive = false;
        var sharing = new AccountSharingViewModel(true);
        sharing.Load(Array.Empty<AccountOwnerOption>(), closed);
        sharing.Update(AccountOwnerKind.Store, CashEnums.AccountCash, "s1");

        Assert.False(sharing.IsDrawerOffered);
    }

    [Theory]
    [InlineData(true, "\"usedByHeadOffice\":true")]
    [InlineData(false, "\"usedByHeadOffice\":false")]
    [InlineData(null, null)]
    public void Requests_send_the_flag_only_when_the_tick_box_is_shown(bool? value, string? expected)
    {
        foreach (var json in new[]
        {
            JsonSerializer.Serialize(new CreateAccountRequest { UsedByHeadOffice = value }),
            JsonSerializer.Serialize(new UpdateAccountRequest { UsedByHeadOffice = value }),
        })
        {
            if (expected == null) Assert.DoesNotContain("usedByHeadOffice", json);
            else Assert.Contains(expected, json);
        }
    }

    [Theory]
    // Head office money paid from the shared drawer is not the drawer store's advance.
    [InlineData(true, null, true, null)]
    [InlineData(true, "akole", true, null)]
    [InlineData(true, "sangmner", true, "sangmner")]
    // The store's own people and every other account are as before.
    [InlineData(true, null, false, "sangmner")]
    [InlineData(false, null, true, "sangmner")]
    public void An_advance_from_the_shared_drawer_belongs_to_the_borrowing_scope(
        bool shared, string? borrowerStore, bool central, string? expected) =>
        Assert.Equal(expected,
            POS.Client.Helpers.AdvanceRules.AdvanceStoreId(Drawer("d", "sangmner", shared), borrowerStore, central));

    private static FakeCashBankService With(params Account[] accounts) =>
        new() { OnGetAccounts = (_, _) => Task.FromResult(accounts.ToList()) };

    [Fact]
    public async Task Receive_from_branch_offers_the_shared_drawer_and_no_other_store_drawer()
    {
        var branch = new FranchiseBranchAccount { StoreId = "akole", StoreName = "Akole", Outstanding = 100m };
        var detail = new FranchiseBranchAccountDetail { Totals = new FranchiseBranchTotals { Outstanding = 100m } };
        var vm = new BranchReceiveViewModel(new FakeBranchAccountsService { Detail = detail },
            With(Drawer("central"), Drawer("own", "akole"), Drawer("shared", "sangmner", true)), branch, null);

        await vm.LoadAsync();

        Assert.Equal(new[] { "central", "shared" }, vm.Settlement!.Accounts.Select(a => a.Id));
    }

    [Fact]
    public async Task A_bonus_for_central_staff_may_come_from_the_shared_drawer()
    {
        var bonus = new GiveBonusViewModel(null!,
            With(Drawer("central"), Drawer("own", "akole"), Drawer("shared", "sangmner", true)),
            new[] { new BonusStaffOption("a", "Asha", null) }, "a");

        await bonus.LoadAccountsAsync();

        Assert.Equal(new[] { "central", "shared" }, bonus.Accounts.Select(a => a.Id));
    }
}
