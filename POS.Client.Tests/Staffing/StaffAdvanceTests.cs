using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staffing;

public class StaffAdvanceTests
{
    private readonly FakeAdvances _advances = new();
    private readonly Rights _rights = new();
    private readonly List<Account> _accounts = new()
    {
        new() { Id = "cash", Name = "Cash Drawer", Type = CashEnums.AccountCash, CurrentBalance = 10_000 },
        new() { Id = "bank", Name = "HDFC", Type = CashEnums.AccountBank, CurrentBalance = 90_000 },
        new() { Id = "upi", Name = "UPI", Type = "upi", CurrentBalance = 90_000 },
    };

    private FakeCashBankService CashBank() => new() { OnGetAccounts = (_, _) => Task.FromResult(_accounts.ToList()) };

    private async Task<GiveAdvanceViewModel> WindowAsync(decimal owed = 0)
    {
        var vm = new GiveAdvanceViewModel(new Models.Staff { Id = "s1", Name = "Asha Patil", StaffCode = "EMP001" },
            _advances, CashBank(), _rights, owed, () => Sample.Today);
        await vm.LoadAccountsAsync();
        return vm;
    }

    [Fact]
    public async Task Only_cash_and_bank_accounts_are_offered()
    {
        var vm = await WindowAsync(owed: 1500);

        Assert.Equal(new[] { "cash", "bank" }, vm.Accounts.Select(a => a.Id));
        Assert.Equal("cash", vm.SelectedAccount!.Id);
        Assert.Equal("Advance already with them: ₹1,500.00", vm.OwedText);
    }

    [Fact]
    public async Task Saving_sends_the_same_request_as_before()
    {
        var vm = await WindowAsync();
        var saved = 0;
        vm.Saved += () => saved++;
        vm.AmountText = "2500";
        vm.SelectedAccount = vm.Accounts[1];
        vm.DueDate = new DateTime(2027, 1, 31);
        vm.Reason = "  Festival ";

        await vm.SaveCommand.ExecuteAsync(null);
        await vm.SaveCommand.ExecuteAsync(null);

        var request = Assert.Single(_advances.Created);
        Assert.Equal(("staff", "s1", "Asha Patil (EMP001)", 2500m, "bank", "bank"),
            (request.CounterpartyType, request.CounterpartyId, request.CounterpartyName, request.Amount,
                request.PaymentMode, request.AccountId));
        Assert.Equal(("2026-12-15", "2027-01-31", "Festival", null), (request.IssueDate, request.DueDate, request.Reason, request.Notes));
        Assert.Equal(1, saved);
        Assert.True(vm.IsSaved);
    }

    [Theory]
    [InlineData("", "greater than zero")]
    [InlineData("12.345", "Enter the amount")]
    [InlineData("0", "greater than zero")]
    [InlineData("20000", "holds only ₹10,000.00")]
    public async Task A_bad_amount_is_explained_and_nothing_is_sent(string amount, string message)
    {
        var vm = await WindowAsync();
        vm.AmountText = amount;

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Contains(message, vm.FormMessage);
        Assert.Empty(_advances.Created);
    }

    [Fact]
    public async Task Without_create_right_no_advance_is_given()
    {
        _rights.Deny(AppModules.CashAdvances, PermissionAction.Create);
        var vm = await WindowAsync();
        vm.AmountText = "100";

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.False(vm.CanGive);
        Assert.Empty(_advances.Created);
    }

    [Fact]
    public async Task A_server_refusal_stays_in_the_window()
    {
        _advances.OnCreate = _ => Task.FromResult(new ApiResponse<CashAdvance> { Success = false, Message = "Drawer is closed." });
        var vm = await WindowAsync();
        vm.AmountText = "100";

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Drawer is closed.", vm.FormMessage);
        Assert.False(vm.IsSaved);
    }

    // ── Party Advances ──────────────────────────────────────────────
    private CashAdvanceViewModel Party() => new(_advances, new FakeParties(), _rights, new FakeExporter(), CashBank());

    private static CashAdvance Advance(decimal amount, decimal returned, string status) => new()
    {
        CounterpartyType = "party", CounterpartyName = "Shree Traders", Amount = amount,
        AmountReturned = returned, Status = status,
    };

    [Fact]
    public async Task Party_advances_list_and_total_parties_only()
    {
        _advances.All.AddRange(new[] { Advance(1000, 0, "open"), Advance(500, 500, "settled"), Advance(700, 0, "cancelled") });
        var vm = Party();

        await vm.InitAsync();

        Assert.All(_advances.Lists, l => Assert.Equal("party", l.Type));
        Assert.Equal((1500m, 500m), (vm.TotalGiven, vm.TotalReturned));
        Assert.Equal("Shree Traders (9000000000)", vm.Counterparties.Single().Name);
        Assert.Equal("Party Advances", vm.ExportTitle);
        Assert.DoesNotContain(vm.ExportColumns, c => c.Header is "Type" or "Counterparty");
    }

    [Fact]
    public async Task Party_advance_is_sent_as_a_party()
    {
        var vm = Party();
        await vm.InitAsync();
        vm.SelectedCounterparty = vm.Counterparties[0];
        vm.Amount = 400;

        await vm.CreateAsync();

        Assert.Equal(("party", "p1"), (_advances.Created.Single().CounterpartyType, _advances.Created.Single().CounterpartyId));
    }

    [Fact]
    public async Task A_store_user_gets_nothing_on_Party_Advances()
    {
        _rights.Central = false;
        var vm = Party();

        await vm.InitAsync();

        Assert.Empty(_advances.Lists);
        Assert.False(vm.CanCreate);
        Assert.False(vm.CanExport);
        Assert.True(SupplierScreens.IsBlocked("CashAdvances", _rights));
    }

    [Fact]
    public void The_advance_rule_is_shared()
    {
        var account = new Account { Type = CashEnums.AccountBank, CurrentBalance = 5 };

        Assert.Null(AdvanceRules.Problem(account, 5));
        Assert.NotNull(AdvanceRules.Problem(null, 5));
        Assert.Equal("bank", AdvanceRules.ModeOf(account));
    }
}
