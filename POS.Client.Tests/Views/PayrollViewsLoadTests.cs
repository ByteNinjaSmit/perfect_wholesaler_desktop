using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Staff;
using POS.Client.ViewModels;
using POS.Client.Views.Staff;
using POS.Client.Views.Staff.Controls;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Builds the payroll dashboard and its dialogs against the real App resources and lays them out off screen
/// (never shown), so a bad resource key or row template fails here.
/// </summary>
public class PayrollViewsLoadTests
{
    private static SalaryBoardRow Row() => new()
    {
        RowKey = "a",
        Staff = new SalaryBoardStaff { Id = "a", Name = "Asha Patil", Role = "cashier", StaffCode = "S1", SalaryAmount = 15000 },
        PeriodStart = "2027-02-15", PeriodEnd = "2027-03-16", DueDate = "2027-03-17",
        State = StaffEnums.StatePending, SalaryId = "s1", Amount = 12000, AmountDue = 12000,
        Policy = new SalaryBoardPolicy { CanPay = true, CanPrint = true },
    };

    private static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(1280, 760));
        element.Arrange(new Rect(0, 0, 1280, 760));
        element.UpdateLayout();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    [Fact]
    public void SalaryView_LoadsAndRendersARow()
    {
        WpfStaHost.Drain(); // other view tests' queued bindings must not run inside this layout pass
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var staff = new FakeStaffService { Board = () => new SalaryBoard { Rows = { Row() } } };
            var vm = new StaffSalaryViewModel(staff, null!, null!, new FakePermissions(), null!, null!,
                new FakeCashBankService(), null!, new FakeStaffBonusService());
            vm.LoadBoardAsync().GetAwaiter().GetResult();

            var view = new StaffSalaryView(vm);
            Layout(view);

            Assert.Equal("Asha Patil", Assert.Single(Descendants<InitialsAvatar>(view)).DisplayName);
            Assert.Equal(4, Descendants<MetricCard>(view).Count());
            Assert.Single(Descendants<StatusPill>(view));
            var buttons = Descendants<Button>(view).Select(b => b.Content as string).ToList();
            Assert.Contains("Run Payroll", buttons);
            Assert.Contains("Payslip", buttons);
            Assert.Contains("Pay", buttons);
        });
    }

    [Fact]
    public void PayslipAndRunPayrollWindows_Construct()
    {
        WpfStaHost.Drain(); // other view tests' queued bindings must not run inside this layout pass
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();

            var salary = new StaffSalary { Id = "s1", Basic = 12000, NetPayable = 12000 };
            var slip = new SalaryPayslipWindow(SalaryPayslip.From(salary, new Business { Name = "Acme" }, null));
            Layout((FrameworkElement)slip.Content);

            var batch = new RunPayrollViewModel(new FakeStaffService(), new FakeCashBankService(),
                new[] { Row().ApplyRights(true, true) }, "Run Payroll", "Mar 2027");
            var window = new RunPayrollWindow(batch);
            Layout((FrameworkElement)window.Content);
        });
    }

    [Fact]
    public void BonusScreenAndForm_LoadWithTheSharedSplitRows()
    {
        WpfStaHost.Drain(); // other view tests' queued bindings must not run inside this layout pass
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var bonuses = new FakeStaffBonusService();
            var cashBank = new FakeCashBankService
            {
                OnGetAccounts = (_, _) => Task.FromResult(new List<Account>
                    { new() { Id = "c", Name = "Cash", Type = "cash", IsActive = true } }),
            };

            var screen = new StaffBonusView(new StaffBonusViewModel(
                bonuses, new FakeStaffService(), cashBank, new FakePermissions()));
            Layout(screen);

            var form = new GiveBonusViewModel(bonuses, cashBank,
                new[] { new BonusStaffOption("a", "Asha", null) }, "a");
            form.LoadAccountsAsync().GetAwaiter().GetResult();
            var window = new GiveBonusWindow(form);
            var content = (FrameworkElement)window.Content;
            Layout(content);

            Assert.Single(form.Legs);
            Assert.NotEmpty(Descendants<POS.Client.Views.Common.SettlementLegsEditor>(content));
            Assert.Contains(Descendants<ComboBox>(content), c => c.SelectedItem is Account);
        });
    }

    [Fact]
    public void ReceivePaymentPanel_StillLoadsWithTheExtractedSplitRows()
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var vm = new SaleSettlementViewModel(
                _ => Task.FromResult((true, string.Empty)), new FakeCashBankService(),
                new SaleDetail(), null, null);
            vm.Legs.Add(new SettlementLeg { Amount = 10 });

            var panel = new POS.Client.Views.Common.SettlementPanel { DataContext = vm };
            Layout(panel);

            Assert.Single(Descendants<POS.Client.Views.Common.SettlementLegsEditor>(panel));
            Assert.Contains(Descendants<TextBox>(panel), t => t.Text == "10.00");
        });
    }

    [Theory]
    [InlineData("Ravi Kumar Patil", "RP")]
    [InlineData("asha", "A")]
    [InlineData("", "?")]
    public void Avatar_TakesFirstAndLastInitial(string name, string expected) =>
        Assert.Equal(expected, InitialsAvatar.Initials(name));
}
