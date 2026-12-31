using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Reports;
using POS.Client.Tests.Staff;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using POS.Client.Views.Staff;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The one Staff screen and its windows, laid out off screen with a shop's real sizes and names.</summary>
public class StaffHubLayoutTests
{
    private static readonly string[] Names =
    {
        "Sunita Balasaheb Gaikwad", "Ramesh Kulkarni", "Mohammed Irfan Abdul Sattar Shaikh", "Asha Patil",
        "Dnyaneshwar Vitthalrao Deshmukh", "Priya Sharma", "Ganesh More", "Kavita Jadhav", "Sanjay Pawar",
        "Vaishali Bhausaheb Thorat", "Amol Kale", "Rekha Shinde", "Yogesh Wagh", "Meena Salunkhe",
    };

    private static StaffOverviewRow Person(int i)
    {
        var state = (i % 4) switch
        {
            0 => AttendanceBoardRow.NotMarked,
            1 => AttendanceBoardRow.CheckedIn,
            2 => AttendanceBoardRow.CheckedOut,
            _ => AttendanceBoardRow.MarkedAbsent,
        };
        return StaffHubHarness.Row($"{i + 1:0000}", Names[i], state,
            due: i % 3 == 1 ? 125430.50m : 0, advance: i % 5 == 0 ? 87180 : 0, left: i == 13,
            role: i % 2 == 0 ? "salesman" : "cashier", cycles: i == 4 ? 3 : 1);
    }

    private static SalaryPreview Preview(GenerateSalaryRequest request)
    {
        var cut = Math.Min(request.AdvanceToCut ?? 87180, 15000);
        return new SalaryPreview
        {
            Cycle = new SalaryCycle { PeriodStart = "2027-01-16", PeriodEnd = "2027-02-14", DueDate = "2027-02-15" },
            Days = new SalaryPreviewDays { PayableDays = 28, Present = 28, Absent = 2 },
            PerDayRate = 500, Basic = 14000, Incentive = 1000, Gross = 15000, NetPayable = 15000 - cut,
            Advance = new SalaryPreviewAdvance { OpenBalance = 87180, Deducted = cut },
        };
    }

    private static StaffHubHarness Harness()
    {
        var harness = new StaffHubHarness();
        harness.Load(Enumerable.Range(0, Names.Length).Select(Person).ToArray());
        harness.Stores.Add(new Store { Id = "s1", Name = "PERFECT WHOLESALER SANGAMNER" });
        harness.Staff.OnPreview = r => Task.FromResult(new ApiResponse<SalaryPreview> { Success = true, Data = Preview(r) });
        harness.Staff.Board = () => Board();
        return harness;
    }

    private static SalaryBoard Board() => new()
    {
        Rows = Enumerable.Range(0, 8).Select(i => new SalaryBoardRow
        {
            RowKey = $"{i}",
            Staff = new SalaryBoardStaff { Id = $"{i}", Name = Names[i], Role = "salesman", StaffCode = $"EMP-000{i}", SalaryAmount = 15000 },
            PeriodStart = "2027-02-15", PeriodEnd = "2027-03-16", DueDate = "2027-03-17",
            State = StaffEnums.StatePending, SalaryId = $"s{i}", Amount = 125430.50m, AmountDue = 125430.50m,
            Policy = new SalaryBoardPolicy { CanPay = true, CanPrint = true, CanRegenerate = true, CanCancel = true, CanLock = true },
        }).ToList(),
        Stats = new SalaryBoardStats { TotalPayable = 1003444, Remaining = 1003444 },
    };

    private static (FittedViewHost Host, StaffHubViewModel Hub) Screen(double width, double height, string open = "Staff")
    {
        StaffHubViewModel hub = null!;
        var host = new FittedViewHost(() =>
        {
            hub = Harness().Hub();
            var view = new StaffHubView(hub);
            view.Open(open);
            return view;
        }, width, height);
        return (host, hub);
    }

    private static IEnumerable<T> Visible<T>(DependencyObject root) where T : FrameworkElement
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match) yield return match;
            foreach (var nested in Visible<T>(child)) yield return nested;
        }
    }

    // Buttons and inputs outside grids (which scroll) must be wholly inside the screen.
    private static void AssertNothingCutOff(FrameworkElement screen)
    {
        var bounds = new Rect(0, 0, screen.ActualWidth + 1, screen.ActualHeight + 1);
        foreach (var control in Visible<Control>(screen).Where(c => c is Button or ComboBox or TextBox && !Scrolls(c)))
        {
            var box = control.TransformToAncestor(screen)
                .TransformBounds(new Rect(0, 0, control.ActualWidth, control.ActualHeight));
            Assert.True(bounds.Contains(box), $"{control.GetType().Name} '{(control as ContentControl)?.Content}' at {box}");
        }
    }

    private static bool Scrolls(DependencyObject element)
    {
        for (var at = VisualTreeHelper.GetParent(element); at != null; at = VisualTreeHelper.GetParent(at))
            if (at is ScrollViewer or DataGrid) return true;
        return false;
    }

    private static void AssertGridsFit(FittedViewHost host) =>
        Assert.All(DataGridFitterTests.VisibleGrids(host).Where(g => g.Items.Count > 0),
            DataGridFitterTests.AssertNoHorizontalScroll);

    [Theory]
    [InlineData(1280, 680)]
    [InlineData(1920, 990)]
    public void StaffTab_FitsWithThePanelOpen(double width, double height)
    {
        var (host, hub) = Screen(width, height);
        using (host)
        {
            host.Do(() =>
            {
                Assert.Equal(14 - 1, hub.Overview.Rows.Count(r => !r.IsLeft));
                hub.Overview.SelectedItem = hub.Overview.Rows.First(r => r.Id == "0002");
            });
            host.Do(() =>
            {
                ViewPicture.Save(host.Frame, $"staff-tab-{width}");
                AssertNothingCutOff(host.Content);
                AssertGridsFit(host);
                var grid = DataGridFitterTests.VisibleGrids(host).Single(g => g.Name == "StaffGrid");
                Assert.True(grid.ActualHeight > 250, $"the list is only {grid.ActualHeight:0} high");
            });
            host.Do(() => hub.Overview.Panel.Section = StaffPersonPanelViewModel.ProfileSection);
            host.Do(() => ViewPicture.Save(host.Frame, $"staff-panel-profile-{width}"));
            host.Do(() => hub.Overview.TogglePanelCommand.Execute(null));
            host.Do(() =>
            {
                ViewPicture.Save(host.Frame, $"staff-tab-nopanel-{width}");
                AssertGridsFit(host);
            });
        }
    }

    [Theory]
    [InlineData(1280, 680)]
    [InlineData(1920, 990)]
    public void SalaryTab_FitsInsideTheStaffScreen(double width, double height)
    {
        var (host, _) = Screen(width, height, "StaffSalary");
        using (host)
        {
            host.Do(() =>
            {
                ViewPicture.Save(host.Frame, $"staff-salary-{width}");
                AssertNothingCutOff(host.Content);
                AssertGridsFit(host);
            });
        }
    }

    [Theory]
    [InlineData("StaffAttendance", 1280, 680)]
    [InlineData("StaffAttendance", 1920, 990)]
    [InlineData("StaffBonus", 1280, 680)]
    [InlineData("StaffBonus", 1920, 990)]
    public void AttendanceAndMoneyTabs_FitInsideTheStaffScreen(string open, double width, double height)
    {
        var (host, _) = Screen(width, height, open);
        using (host)
        {
            host.Do(() =>
            {
                ViewPicture.Save(host.Frame, $"hub-{open}-{width}");
                AssertNothingCutOff(host.Content);
                AssertGridsFit(host);
            });
        }
    }

    [Theory]
    [InlineData(StaffPersonPanelViewModel.AttendanceSection)]
    [InlineData(StaffPersonPanelViewModel.MoneySection)]
    public void ThePanelSections_FitBesideTheList(int section)
    {
        var (host, hub) = Screen(1280, 680);
        using (host)
        {
            host.Do(() => hub.Overview.SelectedItem = hub.Overview.Rows.First(r => r.Id == "0001"));
            host.Do(() => hub.Overview.Panel.Section = section);
            host.Do(() =>
            {
                ViewPicture.Save(host.Frame, $"hub-panel-{section}");
                AssertNothingCutOff(host.Content);
                AssertGridsFit(host);
            });
        }
    }

    [Fact]
    public void Incentives_ShowOnTheSalaryTab()
    {
        var harness = Harness();
        harness.IncentiveRows.Add(new StaffIncentive
        {
            Id = "i1", Month = "2027-02", Target = 500000, Achievement = 625430.50m, BonusPercent = 1.5m,
            BonusFlat = 1000, ComputedAmount = 10381.46m, StaffRef = new StaffRef { Id = "a", Name = Names[4] },
        });
        using var host = new FittedViewHost(() =>
        {
            var view = new StaffHubView(harness.Hub());
            view.Open("StaffIncentive");
            return view;
        }, 1280, 680);

        host.Do(() =>
        {
            ViewPicture.Save(host.Frame, "staff-incentives-1280");
            AssertNothingCutOff(host.Content);
            AssertGridsFit(host);
        });
    }

    // ── Windows ────────────────────────────────────────────────────
    private static FittedViewHost Dialog(Func<Window> build, double width, double height) => new(() =>
    {
        var window = build();
        var content = (FrameworkElement)window.Content;
        var context = window.DataContext;
        window.Content = null;
        content.DataContext = context;
        return content;
    }, width, height);

    private static StaffOverviewRow Due(string? salaryId = null) =>
        StaffHubHarness.Row("0001", Names[2], AttendanceBoardRow.CheckedIn, due: 15000, advance: 87180, salaryId: salaryId);

    [Fact]
    public void PayWindow_ShowsTheWorkingsAndTheAdvanceBox()
    {
        var harness = Harness();
        var cashBank = new FakeCashBankService
        {
            OnGetAccounts = (_, _) => Task.FromResult(new List<Account>
                { new() { Id = "c", Name = "Cash Drawer", Type = CashEnums.AccountCash, CurrentBalance = 125430, IsActive = true } }),
        };
        StaffPayViewModel vm = null!;
        using var host = Dialog(() =>
        {
            vm = new StaffPayViewModel(harness.Staff, cashBank, harness.Permissions, Due());
            var window = new StaffPayWindow(vm);
            vm.InitCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            return window;
        }, 484, 621);

        host.Do(() =>
        {
            ViewPicture.Save(host.Frame, "staff-pay");
            AssertNothingCutOff(host.Content);
            Assert.True(vm.AdvanceCut.IsVisible);
        });
    }

    [Fact]
    public void PayWindow_WithNothingDue_OffersAnAdvance()
    {
        var harness = Harness();
        using var host = Dialog(() =>
        {
            var vm = new StaffPayViewModel(harness.Staff, new FakeCashBankService(), harness.Permissions,
                StaffHubHarness.Row("0001", Names[2]));
            var window = new StaffPayWindow(vm);
            vm.InitCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            return window;
        }, 484, 621);

        host.Do(() => ViewPicture.Save(host.Frame, "staff-pay-nothing-due"));
    }

    [Theory]
    [InlineData(false, "staff-form")]
    [InlineData(true, "staff-form-more")]
    public void StaffWindow_AsksWhatIsNeededFirst(bool more, string picture)
    {
        var harness = Harness();
        using var host = Dialog(() =>
        {
            var stores = CreditStub.Of<Services.Interfaces.IStoreService>((_, _) => Task.FromResult(harness.Stores.ToList()));
            var vm = new StaffFormViewModel(harness.Staff, stores, harness.Permissions,
                new FakeAuth(new UserInfo { Role = "super_admin" }), null);
            var window = new StaffFormWindow(vm);
            vm.InitCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            ((Expander)window.FindName("MoreDetails")).IsExpanded = more;
            return window;
        }, 544, 581);

        host.Do(() =>
        {
            ViewPicture.Save(host.Frame, picture);
            AssertNothingCutOff(host.Content);
        });
    }

    [Fact]
    public void IncentiveWindow_Fits()
    {
        var harness = Harness();
        using var host = Dialog(() =>
        {
            var vm = new IncentiveEditViewModel(CreditStub.Of<Services.Interfaces.IStaffIncentiveService>((_, _) =>
                    Task.FromResult(new PagedResponse<StaffIncentive>())),
                harness.Staff, harness.Permissions, Person(0).Staff);
            var window = new IncentiveWindow(vm);
            vm.InitCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            return window;
        }, 444, 520);

        host.Do(() => ViewPicture.Save(host.Frame, "staff-incentive-window"));
    }

    [Fact]
    public void SalaryPreviewWindow_HasTheSameAdvanceBox()
    {
        var harness = Harness();
        using var host = Dialog(() =>
        {
            var vm = new SalaryPreviewViewModel(harness.Staff, SalaryPreviewMode.Generate, "0001", Names[2], "2027-01-16", null);
            var window = new SalaryPreviewWindow(vm);
            vm.InitCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            return window;
        }, 760, 601);

        host.Do(() =>
        {
            ViewPicture.Save(host.Frame, "staff-salary-preview");
            AssertNothingCutOff(host.Content);
        });
    }
}
