using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using Xunit;

namespace POS.Client.Tests.Staff;

public class StaffPayViewModelTests
{
    private const decimal Owes = 87180;
    private const decimal Gross = 15000;

    /// <summary>A pretend server: one cycle of ₹15,000 and an ₹87,180 advance.</summary>
    private sealed class Server
    {
        public FakeStaffService Staff { get; } = new();
        public StaffSalary? Salary { get; private set; }

        public Server()
        {
            Staff.OnPreview = r => Ok(Preview(r));
            Staff.OnGenerate = r =>
            {
                Salary = Record(Cut(r.AdvanceToCut), r.Bonus ?? 0);
                return Ok(Salary);
            };
            Staff.OnRegenerate = (_, r) =>
            {
                Salary = Record(Cut(r.AdvanceToCut), r.Bonus ?? 0);
                return Ok(Salary);
            };
            Staff.OnSalary = _ => Salary;
        }

        public void Already(decimal cut, decimal paid = 0, decimal perDay = 500)
        {
            Salary = Record(cut, 0);
            Salary.AmountPaid = paid;
            Salary.PerDayRate = perDay;
            if (paid > 0) Salary.State = StaffEnums.StatePartial;
        }

        private static decimal Cut(decimal? asked) => Math.Min(asked ?? Owes, Gross);

        private static StaffSalary Record(decimal cut, decimal bonus) => new()
        {
            Id = "sal", Basic = Gross, Bonus = bonus, DeductionAdvance = cut, NetPayable = Gross + bonus - cut,
            PerDayRate = 500, PayableDays = 30, Status = "pending", State = StaffEnums.StatePending,
        };

        private static SalaryPreview Preview(GenerateSalaryRequest r)
        {
            var cut = Cut(r.AdvanceToCut);
            return new SalaryPreview
            {
                Cycle = new SalaryCycle(), Basic = Gross, Bonus = r.Bonus ?? 0, Gross = Gross + (r.Bonus ?? 0),
                NetPayable = Gross + (r.Bonus ?? 0) - cut,
                Advance = new SalaryPreviewAdvance { OpenBalance = Owes, Deducted = cut },
            };
        }

        private static Task<ApiResponse<T>> Ok<T>(T data) => Task.FromResult(new ApiResponse<T> { Success = true, Data = data });
    }

    private static async Task<StaffPayViewModel> Open(Server server, string? salaryId = null,
        CreditPermissions? permissions = null)
    {
        var row = StaffHubHarness.Row("a", "Asha", due: Gross, advance: Owes, salaryId: salaryId);
        var vm = new StaffPayViewModel(server.Staff, new FakeCashBankService(),
            permissions ?? new CreditPermissions(superAdmin: true), row) { Confirm = (_, _) => true };
        await vm.InitCommand.ExecuteAsync(null);
        return vm;
    }

    private static Task Debounce() => Task.Delay(700);

    [Fact]
    public async Task Untouched_TheBoxShowsWhatTheServerWouldCut_AndNothingIsSent()
    {
        var server = new Server();

        var vm = await Open(server);

        Assert.Equal(Gross, vm.AdvanceCut.Amount);
        Assert.Null(server.Staff.Previews[0].AdvanceToCut);
        Assert.Contains("87,180", vm.AdvanceCut.Label);
        Assert.True(vm.IsSettleOnly);
    }

    [Fact]
    public async Task APartialCut_UpdatesTakeHome_AndIsGeneratedThenPaidOnce()
    {
        var server = new Server();
        var vm = await Open(server);

        vm.AdvanceCut.Amount = 5000;
        Assert.False(vm.CanSubmit); // not while the figures are being worked out again
        await Debounce();

        Assert.Equal(10000, vm.Amount);
        Assert.Contains("82,180", vm.AdvanceCut.LeftText);

        var done = 0;
        vm.Completed += () => done++;
        await vm.SubmitCommand.ExecuteAsync(null);
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(5000, Assert.Single(server.Staff.Generated).AdvanceToCut);
        Assert.Empty(server.Staff.Regenerated);
        Assert.Equal(10000, server.Staff.Payments[0].Request.Amount);
        Assert.True(done >= 1);
    }

    [Theory]
    [InlineData(20000)]
    [InlineData(-1)]
    public async Task AnImpossibleCut_CannotBeSubmitted(int cut)
    {
        var server = new Server();
        var vm = await Open(server);

        vm.AdvanceCut.Amount = cut;
        await Debounce();

        Assert.False(vm.CanSubmit);
        Assert.NotEmpty(vm.AdvanceCut.Error);
    }

    [Fact]
    public async Task APaymentFailureAfterGenerating_NeverGeneratesAgain()
    {
        var server = new Server();
        var vm = await Open(server);
        vm.AdvanceCut.Amount = 0;
        await Debounce();
        server.Staff.OnPay = (_, _) => Task.FromResult(
            new ApiResponse<StaffSalary> { Success = false, Message = "Insufficient balance" });

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Contains("generated but the payment was not made", vm.ErrorMessage);
        Assert.True(vm.Changed);

        server.Staff.OnPay = (_, _) => Task.FromResult(new ApiResponse<StaffSalary> { Success = true });
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Single(server.Staff.Generated);
        Assert.Equal(2, server.Staff.Payments.Count);
    }

    [Fact]
    public async Task TwoClicks_PayOnce()
    {
        var server = new Server();
        server.Already(cut: 5000);
        var gate = new TaskCompletionSource<ApiResponse<StaffSalary>>();
        server.Staff.OnPay = (_, _) => gate.Task;
        var vm = await Open(server, "sal");

        var first = vm.SubmitCommand.ExecuteAsync(null);
        var second = vm.SubmitCommand.ExecuteAsync(null);
        gate.SetResult(new ApiResponse<StaffSalary> { Success = true });
        await Task.WhenAll(first, second);

        Assert.Single(server.Staff.Payments);
    }

    [Fact]
    public async Task AGeneratedUnpaidSalary_WithAChangedCut_IsRegeneratedBeforePaying()
    {
        var server = new Server();
        server.Already(cut: 15000);
        var vm = await Open(server, "sal");
        Assert.False(vm.AdvanceCut.IsReadOnly);
        Assert.Equal(15000, vm.AdvanceCut.Amount);

        vm.AdvanceCut.Amount = 3000;
        await Debounce();
        Assert.Equal(12000, vm.Amount);
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(3000, Assert.Single(server.Staff.Regenerated).Request.AdvanceToCut);
        Assert.Empty(server.Staff.Generated);
        Assert.Equal(12000, Assert.Single(server.Staff.Payments).Request.Amount);
    }

    [Fact]
    public async Task AGeneratedSalary_WithTheCutLeftAlone_IsPaidAsItIs()
    {
        var server = new Server();
        server.Already(cut: 5000);
        var vm = await Open(server, "sal");

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Empty(server.Staff.Regenerated);
        Assert.Equal(10000, Assert.Single(server.Staff.Payments).Request.Amount);
    }

    [Theory]
    [InlineData(1000, 500)]
    [InlineData(0, 0)]
    public async Task APartPaidOrOldSalary_ShowsTheStoredCutReadOnly(int paid, int perDay)
    {
        var server = new Server();
        server.Already(cut: 5000, paid: paid, perDay: perDay);

        var vm = await Open(server, "sal");

        Assert.True(vm.AdvanceCut.IsReadOnly);
        Assert.Equal(5000, vm.AdvanceCut.Amount);
        Assert.Empty(server.Staff.Previews);
    }

    [Fact]
    public async Task ADueThatChangedElsewhere_IsNotPaidWithoutShowingIt()
    {
        var server = new Server();
        server.Already(cut: 5000);
        var vm = await Open(server, "sal");
        server.Already(cut: 9000);

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Empty(server.Staff.Payments);
        Assert.Equal(6000, vm.Amount);
        Assert.Contains("now", vm.ErrorMessage);
    }

    [Fact]
    public async Task WithoutTheRightToPay_NothingCanBeSubmitted()
    {
        var vm = await Open(new Server(), permissions: new CreditPermissions(rights: new[] { AppModules.StaffSalary }));

        Assert.False(vm.CanSubmit);
        Assert.True(vm.AdvanceCut.IsReadOnly);
    }

    [Fact]
    public async Task RegeneratingFromTheSalaryTab_KeepsAPartialCut()
    {
        var server = new Server();
        server.Already(cut: 4000);
        var vm = new SalaryPreviewViewModel(server.Staff, SalaryPreviewMode.Regenerate, "a", "Asha", null, "sal");

        await vm.InitCommand.ExecuteAsync(null);
        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(4000, vm.AdvanceCut.Amount);
        Assert.Equal(4000, Assert.Single(server.Staff.Regenerated).Request.AdvanceToCut);
    }

    [Fact]
    public void TheCutIsLeftOutOfTheBody_WhenNothingWasChosen()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new GenerateSalaryRequest { StaffId = "a" });
        var chosen = System.Text.Json.JsonSerializer.Serialize(new RegenerateSalaryRequest { AdvanceToCut = 0 });

        Assert.DoesNotContain("advanceToCut", json);
        Assert.Contains("\"advanceToCut\":0", chosen);
    }
}
