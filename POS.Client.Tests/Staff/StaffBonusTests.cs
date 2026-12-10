using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Staff;

public class StaffBonusTests
{
    private static readonly BonusStaffOption Asha = new("a", "Asha (S1)", "store1");

    private static Account Acct(string id, string type, string? storeId = "store1") => new()
    {
        Id = id, Name = id, Type = type, IsActive = true,
        Store = storeId == null ? null : new PopulatedRef { Id = storeId, Name = storeId },
    };

    private static async Task<(GiveBonusViewModel Vm, FakeStaffBonusService Bonuses)> Form()
    {
        var bonuses = new FakeStaffBonusService();
        var cashBank = new FakeCashBankService
        {
            OnGetAccounts = (_, _) => Task.FromResult(new List<Account>
            {
                Acct("drawer", "cash"), Acct("head", "bank", null), Acct("other", "cash", "store2"),
            }),
        };
        var vm = new GiveBonusViewModel(bonuses, cashBank, new[] { Asha }, Asha.Id);
        await vm.LoadAccountsAsync();
        return (vm, bonuses);
    }

    private static void Fill(GiveBonusViewModel vm, decimal amount = 500)
    {
        vm.Amount = amount;
        vm.Note = "Diwali";
    }

    [Fact]
    public async Task Money_OffersOnlyTheStaffStoreAndHeadOfficeAccounts_AndSendsTheLeg()
    {
        var (vm, bonuses) = await Form();
        Assert.Equal(new[] { "drawer", "head" }, vm.Accounts.Select(a => a.Id));
        Fill(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        var sent = Assert.Single(bonuses.Given);
        Assert.Equal(StaffBonusConstants.MethodCashBank, sent.Method);
        Assert.Equal(500, Assert.Single(sent.Legs!).Amount);
        Assert.Null(sent.SaleInvoiceNo);
        Assert.True(vm.IsSaved);
    }

    [Fact]
    public async Task Split_MustAddUpToTheBonus()
    {
        var (vm, bonuses) = await Form();
        Fill(vm);
        vm.Legs[0].Amount = 300;

        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Empty(bonuses.Given);
        Assert.Contains("add up", vm.FormMessage);

        vm.AddLegCommand.Execute(null);
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(new[] { ("drawer", 300m), ("head", 200m) },
            Assert.Single(bonuses.Given).Legs!.Select(l => (l.AccountId, l.Amount)));
    }

    [Fact]
    public async Task DoubleClick_GivesTheBonusOnce()
    {
        var (vm, bonuses) = await Form();
        var gate = new TaskCompletionSource<ApiResponse<StaffBonusRecord>>();
        bonuses.OnGive = _ => gate.Task;
        Fill(vm);

        var first = vm.SaveCommand.ExecuteAsync(null);
        var second = vm.SaveCommand.ExecuteAsync(null);
        gate.SetResult(new ApiResponse<StaffBonusRecord> { Success = true });
        await Task.WhenAll(first, second);
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Single(bonuses.Given);
    }

    [Fact]
    public async Task Goods_ChecksTheInvoiceAndSendsNoMoneyLegs()
    {
        var (vm, bonuses) = await Form();
        bonuses.Preview = new BonusInvoicePreview { BillNo = "124", InvoiceTotal = 900, Unpaid = 900, Available = 900 };
        vm.IsGoods = true;
        vm.Note = "Diwali";
        vm.InvoiceNo = "124";

        await vm.CheckInvoiceCommand.ExecuteAsync(null);
        await vm.SaveCommand.ExecuteAsync(null);

        var sent = Assert.Single(bonuses.Given);
        Assert.Equal((StaffBonusConstants.MethodGoods, "124", 900m), (sent.Method, sent.SaleInvoiceNo, sent.Amount));
        Assert.Null(sent.Legs);
    }

    [Fact]
    public async Task ServerRefusal_KeepsTheFormOpenWithTheReason()
    {
        var (vm, bonuses) = await Form();
        bonuses.OnGive = _ => Task.FromResult(
            new ApiResponse<StaffBonusRecord> { Success = false, Message = "Insufficient balance" });
        Fill(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        Assert.False(vm.IsSaved);
        Assert.Contains("Insufficient", vm.FormMessage);
    }

    [Fact]
    public async Task List_SendsTheFiltersAndTotalsTheRows()
    {
        var bonuses = new FakeStaffBonusService
        {
            Rows = { new StaffBonusRecord { Amount = 500 }, new StaffBonusRecord { Amount = 250 } },
        };
        var vm = new StaffBonusViewModel(bonuses, new FakeStaffService(), new FakeCashBankService(), new FakePermissions())
        {
            FromDate = new DateTime(2026, 11, 1),
            ToDate = new DateTime(2026, 11, 30),
        };
        vm.StaffFilter = Asha;
        vm.MethodFilter = vm.MethodFilters[2];

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal((new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), "a", StaffBonusConstants.MethodGoods),
            Assert.Single(bonuses.Queries));
        Assert.Contains("2 bonus(es)", vm.SummaryText);
        Assert.Contains("750", vm.SummaryText);
    }

    [Fact]
    public async Task PayrollRow_OpensTheFormForThatStaffMember_ButNotForSomeoneWhoLeft()
    {
        var bonuses = new FakeStaffBonusService();
        var vm = new StaffSalaryViewModel(new FakeStaffService(), null!, null!, new FakePermissions(), null!, null!,
            new FakeCashBankService(), null!, bonuses);
        var opened = new List<GiveBonusViewModel>();
        vm.ShowGiveBonus = opened.Add;

        await vm.GiveBonusCommand.ExecuteAsync(new SalaryBoardRow
        {
            Staff = new SalaryBoardStaff { Id = "a", Name = "Asha", StaffCode = "S1", StoreId = "store1" },
        });
        await vm.GiveBonusCommand.ExecuteAsync(new SalaryBoardRow
        {
            Staff = new SalaryBoardStaff { Id = "b", Name = "Bala", Status = "inactive" },
        });

        Assert.Equal("a", Assert.Single(opened).SelectedStaff!.Id);
    }

    [Fact]
    public void Payslip_ShowsASeparateBonusWithoutAddingItToThePay()
    {
        var salary = new StaffSalary
        {
            Id = "s1", Basic = 12000, NetPayable = 12000, Notes = "March",
            SeparateBonuses = new List<StaffBonusRecord>
            {
                new() { Date = "2027-03-01", Amount = 500, Method = StaffBonusConstants.MethodCashBank, Note = "Diwali" },
            },
        };

        var slip = SalaryPayslip.From(salary, null, null);

        Assert.True(slip.HasSeparateBonuses);
        Assert.Contains("Diwali", Assert.Single(slip.SeparateBonuses));
        Assert.Equal(12000, slip.Slip.NetPayable);
        Assert.Equal(12000, slip.Earnings.Sum(l => l.Amount));
        Assert.StartsWith("March", slip.Slip.Notes);
        Assert.Contains(StaffBonusConstants.PaidSeparately, slip.Slip.Notes);
    }
}

internal sealed class FakeStaffBonusService : IStaffBonusService
{
    public List<StaffBonusRecord> Rows { get; } = new();
    public List<GiveStaffBonusRequest> Given { get; } = new();
    public List<(DateTime From, DateTime To, string? StaffId, string? Method)> Queries { get; } = new();
    public BonusInvoicePreview? Preview { get; set; }
    public Func<GiveStaffBonusRequest, Task<ApiResponse<StaffBonusRecord>>> OnGive { get; set; } =
        _ => Task.FromResult(new ApiResponse<StaffBonusRecord> { Success = true });

    public Task<PaginatedApiResponse<StaffBonusRecord>> GetBonusesAsync(
        DateTime from, DateTime to, string? staffId = null, string? method = null)
    {
        Queries.Add((from, to, staffId, method));
        return Task.FromResult(new PaginatedApiResponse<StaffBonusRecord> { Success = true, Data = Rows.ToList() });
    }

    public Task<BonusInvoicePreview?> PreviewInvoiceAsync(string staffId, string invoiceNo) => Task.FromResult(Preview);

    public Task<ApiResponse<StaffBonusRecord>> GiveAsync(GiveStaffBonusRequest request)
    {
        Given.Add(request);
        return OnGive(request);
    }
}
