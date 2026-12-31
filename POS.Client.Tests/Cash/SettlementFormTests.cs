using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Cash;

/// <summary>The receive payment form: why Save is off, and an empty or failed account list.</summary>
public class SettlementFormTests
{
    private static readonly Account Drawer = new() { Id = "c1", Type = "cash", Name = "Cash in Hand", IsActive = true };

    private static SaleSettlementViewModel Form(FakeCashBankService cashBank, decimal due = 752538m) => new(
        _ => Task.FromResult((true, string.Empty)), cashBank,
        new SaleDetail { Summary = new SaleSummaryNested { GrandTotal = due, FinalAmount = due } }, null, null);

    private static FakeCashBankService With(params Account[] accounts) =>
        new() { OnGetAccounts = (_, _) => Task.FromResult(accounts.ToList()) };

    [Fact]
    public async Task Save_says_what_is_missing()
    {
        var form = Form(With(Drawer));
        await form.LoadAsync();
        Assert.Equal(string.Empty, form.SaveBlockReason);
        Assert.True(form.ReceiveCommand.CanExecute(null));

        var leg = Assert.Single(form.Legs);
        leg.Account = null;
        AssertOff(form, "Choose the account that receives the money.");

        leg.Account = Drawer;
        leg.Amount = 0m;
        AssertOff(form, "Enter an amount.");

        leg.Amount = 1679605m;
        AssertOff(form, "The amount is more than the outstanding ₹ 7,52,538.00.");

        leg.Amount = 752538m;
        Assert.False(form.HasSaveBlockReason);
        Assert.True(form.ReceiveCommand.CanExecute(null));
    }

    private static void AssertOff(SaleSettlementViewModel form, string reason)
    {
        Assert.Equal(reason, form.SaveBlockReason);
        Assert.True(form.HasSaveBlockReason);
        Assert.False(form.ReceiveCommand.CanExecute(null));
    }

    [Fact]
    public async Task No_account_is_said_plainly_and_retry_loads_again()
    {
        var cashBank = With();
        var form = Form(cashBank);

        await form.LoadAsync();

        Assert.Equal("No account found. Add one in Cash & Bank.", form.AccountsProblem);
        Assert.Empty(form.Legs);
        Assert.False(form.AddLegCommand.CanExecute(null));
        AssertOff(form, "Choose the account that receives the money.");

        cashBank.OnGetAccounts = (_, _) => Task.FromResult(new List<Account> { Drawer });
        await form.RetryAccountsCommand.ExecuteAsync(null);

        Assert.False(form.HasAccountsProblem);
        Assert.Same(Drawer, Assert.Single(form.Legs).Account);
        Assert.True(form.ReceiveCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_failed_load_is_not_shown_as_no_account()
    {
        var cashBank = new FakeCashBankService { OnGetAccounts = (_, _) => throw new InvalidOperationException("Server is down.") };
        var form = Form(cashBank);

        await form.LoadAsync();

        Assert.Equal("Could not load the accounts. Server is down.", form.AccountsProblem);
        Assert.False(form.IsBusy);
        Assert.False(form.ReceiveCommand.CanExecute(null));
    }

    [Fact]
    public async Task No_reason_is_shown_while_the_accounts_load()
    {
        var gate = new TaskCompletionSource<List<Account>>();
        var form = Form(new FakeCashBankService { OnGetAccounts = (_, _) => gate.Task });

        var load = form.LoadAsync();
        Assert.False(form.HasSaveBlockReason);
        Assert.False(form.ReceiveCommand.CanExecute(null));

        gate.SetResult(new List<Account> { Drawer });
        await load;
        Assert.True(form.ReceiveCommand.CanExecute(null));
    }

    [Fact]
    public void A_payment_out_names_the_paying_account()
    {
        var form = new SaleSettlementViewModel(
            _ => Task.FromResult((true, string.Empty)), With(), new SaleDetail(), null, null)
        {
            ChooseAccountReason = SaleSettlementViewModel.ChoosePayingAccountReason,
        };

        Assert.Equal("Choose the account that pays the money.", form.SaveBlockReason);
    }
}
