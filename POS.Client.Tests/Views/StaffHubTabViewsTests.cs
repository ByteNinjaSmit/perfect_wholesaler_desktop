using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Staffing;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Staffing;
using POS.Client.Views.Staff;
using POS.Client.Views.Staff.Controls;
using POS.Client.Views.Staff.Tabs;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The Staff screen's attendance and money views with 14 people and long names, off screen.</summary>
public class StaffHubTabViewsTests
{
    // Room the Staff screen leaves a tab on a 1280x720 and a 1920x1080 window.
    private const double SmallWidth = 1256, SmallHeight = 560, WideWidth = 1896, WideHeight = 900;
    private const double PanelWidth = 340;

    private static List<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        var found = new List<T>();
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) found.Add(match);
            found.AddRange(All<T>(child));
        }
        return found;
    }

    private static bool Visible(FrameworkElement element) => element.IsVisible && element.ActualWidth > 0;

    // Fully inside the given width, measured from the view's left edge.
    private static void AssertInside(FrameworkElement element, FrameworkElement view)
    {
        var right = element.TransformToAncestor(view).Transform(new Point(element.ActualWidth, 0)).X;
        Assert.True(right <= view.ActualWidth + 0.5, $"{element.GetType().Name} ends at {right:N0} of {view.ActualWidth:N0}");
    }

    private static void AssertNoSideScroll(DataGrid grid)
    {
        var scroller = All<ScrollViewer>(grid).First();
        Assert.True(scroller.ScrollableWidth < 1, $"{grid.Name} scrolls sideways by {scroller.ScrollableWidth:N0}");
    }

    private static StaffAttendanceTabViewModel Attendance(Rights? rights = null) =>
        new(new FakeBoard(), new FakeStaff(), rights ?? new Rights(), new FakeExporter(), () => Sample.Today)
        {
            Confirm = (_, _) => false,
        };

    private static FittedViewHost Host(Func<FrameworkElement> build, object viewModel, double width, double height)
    {
        return new FittedViewHost(() =>
        {
            var view = build();
            view.DataContext = viewModel;
            return view;
        }, width, height);
    }

    [Theory]
    [InlineData(SmallWidth, SmallHeight, "attendance-day-1280")]
    [InlineData(WideWidth, WideHeight, "attendance-day-1920")]
    public void The_day_view_fits_with_every_button_on_screen(double width, double height, string picture)
    {
        var vm = Attendance();
        using var host = Host(() => new StaffAttendanceTab(), vm, width, height);
        host.Do(() => _ = vm.ShowAsync(new StaffHubFilter(null, "")));

        host.Do(() =>
        {
            var view = host.Content;
            var grid = All<DataGrid>(view).Single();
            AssertNoSideScroll(grid);
            var buttons = All<Button>(view).Where(Visible).ToList();
            foreach (var label in new[] { "✔ Mark rest present", "Mark all present", "Check out all", "Present", "Absent", "Check Out" })
                Assert.Contains(buttons, b => label.Equals(b.Content));
            foreach (var button in buttons) AssertInside(button, view);
            ViewPicture.Save(host.Frame, picture);
        });
    }

    [Fact]
    public void A_past_day_without_rights_shows_status_words_only()
    {
        var vm = Attendance(new Rights().Deny(AppModules.StaffAttendance, PermissionAction.Create, PermissionAction.Update));
        using var host = Host(() => new StaffAttendanceTab(), vm, SmallWidth, SmallHeight);
        host.Do(() => _ = vm.ShowAsync(new StaffHubFilter(null, "")));

        host.Do(() =>
        {
            var buttons = All<Button>(host.Content).Where(Visible).Select(b => b.Content as string).ToList();
            Assert.DoesNotContain("Present", buttons);
            Assert.DoesNotContain("✔ Mark rest present", buttons);
            Assert.DoesNotContain("Check Out", buttons);
            ViewPicture.Save(host.Frame, "attendance-day-read-only");
        });
    }

    [Theory]
    [InlineData(SmallWidth, SmallHeight, "attendance-month-1280")]
    [InlineData(WideWidth, WideHeight, "attendance-month-1920")]
    public void The_month_register_shows_31_days_without_sideways_scrolling(double width, double height, string picture)
    {
        var vm = Attendance();
        using var host = Host(() => new StaffAttendanceTab(), vm, width, height);
        host.Do(() => _ = vm.ShowAsync(new StaffHubFilter(null, "")));
        host.Do(() => _ = vm.ShowMonthCommand.ExecuteAsync(null));

        host.Do(() =>
        {
            var view = host.Content;
            var rows = (ItemsControl)view.FindName("RegisterRows");
            var first = (DependencyObject)rows.ItemContainerGenerator.ContainerFromIndex(0);
            var squares = All<Button>(first);
            Assert.Equal(31, squares.Count);
            Assert.All(squares, s => Assert.True(s.ActualWidth >= 22, $"square is {s.ActualWidth:N0} wide"));
            foreach (var text in All<TextBlock>(first).Where(Visible)) AssertInside(text, view);
            ViewPicture.Save(host.Frame, picture);
        });
    }

    private static StaffMoneyTabViewModel Money(FakeMoney money) =>
        new(money, new FakeStaff { People = { new Models.Staff { Id = "s0", Name = Sample.Names[1] } } },
            new FakeSettlements(), new FakeCashBankService(), new FakeSlips(), new Rights(), new FakeExporter(),
            () => Sample.Today);

    [Theory]
    [InlineData(SmallWidth, SmallHeight, "money-1280")]
    [InlineData(WideWidth, WideHeight, "money-1920")]
    public void The_money_history_fits_with_totals_and_row_buttons(double width, double height, string picture)
    {
        var vm = Money(new FakeMoney());
        using var host = Host(() => new StaffMoneyTab(), vm, width, height);
        host.Do(() => _ = vm.ShowAsync(new StaffHubFilter(null, "")));
        host.Do(() => vm.ToggleKindCommand.Execute(vm.Tiles[1]));
        host.Do(() => vm.ToggleKindCommand.Execute(vm.Tiles[1]));

        host.Do(() =>
        {
            var view = host.Content;
            AssertNoSideScroll(All<DataGrid>(view).Single());
            var buttons = All<Button>(view).Where(Visible).ToList();
            Assert.Contains(buttons, b => "Receive Back".Equals(b.Content));
            Assert.Contains(buttons, b => "Slip".Equals(b.Content));
            foreach (var button in buttons) AssertInside(button, view);
            Assert.Equal(6, All<Button>((DependencyObject)view.FindName("Tiles")).Count(Visible));
            ViewPicture.Save(host.Frame, picture);
        });
    }

    [Fact]
    public void The_month_calendar_fits_the_side_panel()
    {
        var staff = new FakeStaff
        {
            OnAttendance = (_, start, _) => Task.FromResult(Enumerable.Range(1, 14)
                .Where(d => d != 6)
                .Select(d => new StaffAttendance { Date = start![..8] + d.ToString("00"), Status = d % 5 == 0 ? "absent" : "present" })
                .ToList()),
        };
        var vm = new StaffMonthCalendarViewModel(staff, new Rights(), () => Sample.Today);
        using var host = Host(() => new StaffMonthCalendar(), vm, PanelWidth, 430);
        host.Do(() => _ = vm.ShowAsync(new Models.Staff { Id = "s0", Name = "Asha Patil", JoiningDate = "2025-01-01" }));

        host.Do(() =>
        {
            var view = host.Content;
            var days = All<Button>((DependencyObject)view.FindName("Days")).Where(Visible).ToList();
            Assert.Equal(31, days.Count);
            foreach (var day in days) AssertInside(day, view);
            Assert.All(days, d => Assert.True(d.ActualWidth >= 40));
            ViewPicture.Save(host.Frame, "calendar-340");
        });
    }

    [Fact]
    public void A_persons_money_list_fits_the_side_panel()
    {
        var money = new FakeMoney { All = Sample.MoneyRows().Select(r => { r.Staff.Id = "s0"; return r; }).ToList() };
        var vm = new StaffPersonMoneyViewModel(money, new FakeSlips(), new Rights(), () => Sample.Today);
        using var host = Host(() => new StaffPersonMoneyList(), vm, PanelWidth, 620);
        host.Do(() => _ = vm.ShowAsync("s0"));

        host.Do(() =>
        {
            var view = host.Content;
            var shown = All<TextBlock>(view).Where(Visible).ToList();
            Assert.Contains(shown, t => t.Text == "Advance cut from salary");
            foreach (var text in shown) AssertInside(text, view);
            Assert.DoesNotContain(All<Button>(view).Where(Visible), b => "↻ Retry".Equals(b.Content));
            ViewPicture.Save(host.Frame, "person-money-340");
        });
    }

    [Fact]
    public void The_give_advance_window_shows_everything()
    {
        var accounts = new List<Account>
        {
            new() { Id = "cash", Name = "Sangamner Cash Drawer", Type = CashEnums.AccountCash, CurrentBalance = 48250 },
        };
        var vm = new GiveAdvanceViewModel(
            new Models.Staff { Id = "s1", Name = Sample.Names[1], StaffCode = "EMP002" }, new FakeAdvances(),
            new FakeCashBankService { OnGetAccounts = (_, _) => Task.FromResult(accounts) }, new Rights(), 3500,
            () => Sample.Today);
        GiveAdvanceWindow window = null!;
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = new GiveAdvanceWindow(vm)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000, ShowActivated = false,
            };
            window.Show();
        });
        FittedViewHost.Settle();

        WpfStaHost.Run(() =>
        {
            var content = (ScrollViewer)window.Content;
            Assert.True(content.ScrollableHeight < 1, "the window scrolls");
            Assert.NotNull(vm.SelectedAccount);
            ViewPicture.Save(content, "give-advance");
            window.Close();
        });
    }

    [Fact]
    public void Party_advances_show_party_words_only()
    {
        var advances = new FakeAdvances();
        advances.All.Add(new CashAdvance
        {
            CounterpartyType = "party", CounterpartyName = "Shree Traders and Sons Wholesale (9000000000)", Amount = 25000,
            AmountPending = 20000, AmountReturned = 5000, Status = "partial", IssueDate = "2026-12-01",
        });
        var vm = new CashAdvanceViewModel(advances, new FakeParties(), new Rights(), new FakeExporter(), new FakeCashBankService());
        using var host = new FittedViewHost(() => new CashAdvanceView(vm), SmallWidth, 640);
        host.Do(() => { });

        host.Do(() =>
        {
            var texts = All<TextBlock>(host.Content).Where(Visible).Select(t => t.Text).ToList();
            Assert.Contains("Party*", texts);
            Assert.DoesNotContain(texts, t => t.Contains("Counterparty") || t.Contains("Staff"));
            ViewPicture.Save(host.Frame, "party-advances-1280");
        });
    }
}
