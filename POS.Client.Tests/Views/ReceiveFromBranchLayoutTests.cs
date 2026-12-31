using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using POS.Client.Models;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Cash;
using POS.Client.Views.Common;
using POS.Client.Views.Reports;
using POS.Client.Views.Staff;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// The Receive from Branch dialog with lakh figures at the sizes the shop uses, and the pickers around the shared
/// account. Set PW_RENDER_DIR to save the pictures and look at them by eye.
/// </summary>
public class ReceiveFromBranchLayoutTests
{
    private const decimal Lakhs = 752538m;
    private const decimal MoreLakhs = 1679605m;

    // Dialog width → the room inside its borders and under its title bar (the height is the least the dialog allows).
    private static readonly Dictionary<int, (double Width, double Height)> Sizes = new()
    {
        [980] = (964, 561), [1180] = (1164, 681), [1366] = (1350, 689),
    };

    private static Account Head(string id, string type, string name, decimal balance, string number = "", string upi = "") => new()
    {
        Id = id, Type = type, Name = name, CurrentBalance = balance, AccountNumber = number, UpiId = upi, IsActive = true,
    };

    private static List<Account> HeadOfficeAccounts() => new()
    {
        Head("cash", "cash", "Cash in Hand", Lakhs),
        Head("bank", "bank", "Demo Cooperative Bank Current Account", 125012m, "000111221929"),
        Head("upi", "upi", "Head Office Collections for every branch and the warehouse counter", MoreLakhs,
            upi: "demo.headoffice.collections@examplebank"),
    };

    private static FranchiseBranchAccountDetail Detail() => new()
    {
        Totals = new FranchiseBranchTotals
            { Bills = 124, OldBalance = Lakhs, Sales = MoreLakhs, Received = Lakhs, Outstanding = MoreLakhs },
        OutstandingBills = Enumerable.Range(1, 9).Select(i => new FranchiseOutstandingBill
        {
            BillNo = $"F{100 + i}", BillDate = new DateTime(2026, 12, i), Total = MoreLakhs, Paid = Lakhs,
            Due = MoreLakhs - Lakhs,
        }).ToList(),
        Payments = Enumerable.Range(1, 8).Select(i => new FranchiseBranchPayment
        {
            Date = new DateTime(2026, 12, 20 - i, 18, 30, 0), BillNo = $"F{90 + i}", Method = i % 2 == 0 ? "cash" : "bank",
            AccountName = "Demo Cooperative Bank Current Account", Amount = Lakhs, ReceivedBy = "Head Office",
        }).ToList(),
    };

    private sealed class Dialog : IDisposable
    {
        private readonly FittedViewHost _host;
        public BranchReceiveViewModel Vm { get; }
        public FittedViewHost Host => _host;

        public Dialog(int size, FakeCashBankService cashBank)
        {
            var branch = new FranchiseBranchAccount { StoreId = "s1", StoreName = "North Franchise", Outstanding = MoreLakhs };
            Vm = new BranchReceiveViewModel(new FakeBranchAccountsService { Detail = Detail() }, cashBank, branch, null);
            var (width, height) = Sizes[size];
            _host = new FittedViewHost(() =>
            {
                var window = new BranchReceiveWindow(Vm);
                var content = (FrameworkElement)window.Content;
                window.Content = null;
                content.DataContext = Vm;
                _ = Vm.LoadAsync();
                return new Border { Background = window.Background, Child = content };
            }, width, height);
        }

        public T Single<T>(string? name = null) where T : FrameworkElement =>
            DataGridFitterTests.Descendants<T>(_host.Frame).Single(e => name == null || e.Name == name);

        public void Dispose() => _host.Dispose();
    }

    private static FakeCashBankService With(List<Account> accounts) =>
        new() { OnGetAccounts = (_, _) => Task.FromResult(accounts) };

    [Theory]
    [InlineData(980)]
    [InlineData(1180)]
    [InlineData(1366)]
    public void Dialog_shows_every_figure_whole_and_keeps_save_in_reach(int size)
    {
        using var dialog = new Dialog(size, With(HeadOfficeAccounts()));
        dialog.Host.Do(() =>
        {
            AssertReadable(dialog);
            AssertInside(dialog.Host.Frame, dialog.Single<Button>("SaveButton"));
            Assert.True(dialog.Single<Button>("SaveButton").IsEnabled);
            // From the opening size up, neither table scrolls sideways.
            if (size >= 1180)
                Assert.All(DataGridFitterTests.VisibleGrids(dialog.Host), DataGridFitterTests.AssertNoHorizontalScroll);

            // The form fills its column.
            var form = dialog.Single<SettlementPanel>();
            Assert.Equal(((FrameworkElement)form.Parent).ActualWidth, form.ActualWidth, 1.0);
            SaveIfAsked(dialog.Host.Frame, $"receive-{size}");
        });
    }

    [Theory]
    [InlineData(980)]
    [InlineData(1180)]
    [InlineData(1366)]
    public void A_bank_and_a_cash_leg_fit_and_save_stays_in_reach(int size)
    {
        using var dialog = new Dialog(size, With(HeadOfficeAccounts()));
        dialog.Host.Do(() =>
        {
            var form = dialog.Vm.Settlement!;
            form.Legs[0].Account = form.Accounts.Single(a => a.Id == "bank");
            form.Legs[0].Amount = Lakhs;
            form.AddLegCommand.Execute(null);
            form.Legs[1].Account = form.Accounts.Single(a => a.Id == "cash");
        });
        dialog.Host.Do(() =>
        {
            Assert.Equal(2, dialog.Vm.Settlement!.Legs.Count);
            AssertReadable(dialog);
            AssertSecondLinesWhole(dialog.Host.Frame);
            AssertInside(dialog.Host.Frame, dialog.Single<Button>("SaveButton"));
            SaveIfAsked(dialog.Host.Frame, $"receive-two-legs-{size}");
        });
    }

    [Theory]
    [InlineData(980)]
    [InlineData(1180)]
    [InlineData(1366)]
    public void With_no_account_the_dialog_says_so_and_why_save_is_off(int size)
    {
        using var dialog = new Dialog(size, With(new List<Account>()));
        dialog.Host.Do(() =>
        {
            AssertReadable(dialog);
            Assert.True(dialog.Single<Border>("AccountsProblemBox").IsVisible);
            Assert.False(dialog.Single<Button>("SaveButton").IsEnabled);
            var reason = dialog.Single<TextBlock>("SaveBlockText");
            Assert.Equal("Choose the account that receives the money.", reason.Text);
            AssertInside(dialog.Host.Frame, reason);
            SaveIfAsked(dialog.Host.Frame, $"receive-no-account-{size}");
        });
    }

    [Fact]
    public void Too_much_money_is_explained_under_the_button()
    {
        using var dialog = new Dialog(980, With(HeadOfficeAccounts()));
        dialog.Host.Do(() => dialog.Vm.Settlement!.Legs[0].Amount = MoreLakhs + 1m);
        dialog.Host.Do(() =>
        {
            AssertReadable(dialog);
            Assert.Equal("The amount is more than the outstanding ₹ 16,79,605.00.",
                dialog.Single<TextBlock>("SaveBlockText").Text);
            Assert.False(dialog.Single<Button>("SaveButton").IsEnabled);
            SaveIfAsked(dialog.Host.Frame, "receive-too-much-980");
        });
    }

    [Fact]
    public void Account_list_opens_two_lines_an_account_as_wide_as_the_box()
    {
        using var dialog = new Dialog(980, With(HeadOfficeAccounts()));
        ComboBox combo = null!;
        Popup popup = null!;
        dialog.Host.Do(() =>
        {
            combo = DataGridFitterTests.Descendants<ComboBox>(dialog.Host.Frame).Single(c => c.SelectedItem is Account);
            popup = (Popup)combo.Template.FindName("PART_Popup", combo);
            // A popup cannot stay off screen: keep it see-through (and so click-through) while it is open.
            popup.Child.Opacity = 0;
            combo.IsDropDownOpen = true;
        });
        try
        {
            dialog.Host.Do(() =>
            {
                var list = (FrameworkElement)VisualTreeHelper.GetChild(popup.Child, 0);
                Assert.True(list.ActualWidth >= combo.ActualWidth - 1, $"list {list.ActualWidth:0}, box {combo.ActualWidth:0}");
                Assert.True(list.ActualWidth <= combo.ActualWidth + 40, $"list {list.ActualWidth:0}, box {combo.ActualWidth:0}");

                var texts = DataGridFitterTests.Descendants<TextBlock>(list).Select(t => t.Text).ToList();
                Assert.Contains("Demo Cooperative Bank Current Account · Central (Head Office)", texts);
                Assert.Contains("Bank · ••••1929", texts);
                Assert.Contains(" · Bal ₹1,25,012.00", texts);
                // A long UPI id gives way, never the balance.
                Assert.All(DataGridFitterTests.Descendants<TextBlock>(list).Where(t => t.Text.StartsWith(" · Bal ")),
                    AssertWhole);
                SaveDropDownIfAsked(dialog.Host.Frame, combo, list, "receive-dropdown-980");
            });
        }
        finally { dialog.Host.Do(() => combo.IsDropDownOpen = false); }
    }

    [Theory]
    [InlineData("settlement-window", 626, 561)]
    [InlineData("sale-viewer-tab", 812, 520)]
    public void The_other_hosts_of_the_form_keep_save_in_reach(string name, double width, double height)
    {
        var form = new SaleSettlementViewModel(
            _ => Task.FromResult((true, string.Empty)), With(HeadOfficeAccounts()),
            new SaleDetail { Summary = new SaleSummaryNested { GrandTotal = MoreLakhs, FinalAmount = MoreLakhs } }, null, null)
        {
            PrintEnabled = true,
        };
        using var host = new FittedViewHost(() =>
        {
            _ = form.LoadAsync();
            return new SettlementPanel { DataContext = form };
        }, width, height);

        host.Do(() =>
        {
            AssertNothingClippedOrOverlapping(host.Frame);
            AssertInside(host.Frame, DataGridFitterTests.Descendants<Button>(host.Frame).Single(b => b.Name == "SaveButton"));
            SaveIfAsked(host.Frame, name);
        });
    }

    [Fact]
    public void Give_bonus_pays_from_the_same_two_line_picker()
    {
        var cashBank = With(HeadOfficeAccounts());
        var form = new GiveBonusViewModel(null!, cashBank, new[] { new BonusStaffOption("a", "Asha", null) }, "a");
        using var host = new FittedViewHost(() =>
        {
            var window = new GiveBonusWindow(form);
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            content.DataContext = form;
            // The window's own resources go with its content.
            content.Resources.MergedDictionaries.Add(window.Resources);
            _ = form.LoadAccountsAsync();
            return content;
        }, 544, 560);

        host.Do(() => form.Amount = Lakhs);
        host.Do(() =>
        {
            AssertSecondLinesWhole(host.Frame);
            SaveIfAsked(host.Frame, "give-bonus");
        });
    }

    [Theory]
    [InlineData("s1", "cash-bank-store-user")]
    [InlineData(null, "cash-bank-head-office")]
    public void Cash_and_bank_offers_no_change_of_a_shared_account_to_a_store_user(string? userStore, string picture)
    {
        var shared = Head("bank", "bank", "Demo Cooperative Bank Current Account", Lakhs, "000111221929");
        shared.SharedStores = new List<PopulatedRef> { new() { Id = "s1", Name = "Sangamner" } };
        var own = Head("cash", "cash", "Cash in Hand", MoreLakhs);
        own.Store = new PopulatedRef { Id = "s1", Name = "Sangamner" };
        var vm = new CashBankViewModel(With(new List<Account> { shared, own }), new FakeStoreService(),
            new WarehouseSaleReportTests.StubAuth(new UserInfo { StoreId = userStore, StoreName = "Sangamner" }),
            new FakePermissions(false, POS.Client.Constants.AppModules.CashBank), null!, null!, new FakeWarehouseService());

        using var host = new FittedViewHost(() =>
        {
            var view = new CashBankView(vm);
            _ = vm.InitCommand.ExecuteAsync(null);
            return view;
        }, 1264, 500);

        host.Do(() =>
        {
            int Shown(string action) => DataGridFitterTests.Descendants<Button>(host.Frame)
                .Count(b => System.Windows.Automation.AutomationProperties.GetName(b) == action && b.IsVisible);

            // Head office may change both; a store user only their own drawer. Everyone reads the statement.
            var changeable = userStore == null ? 2 : 1;
            Assert.Equal(2, Shown("Statement"));
            Assert.Equal(changeable, Shown("Edit account"));
            Assert.Equal(changeable, Shown("Add or reduce money"));
            Assert.Equal(changeable, Shown("Delete account"));
            var grid = Assert.Single(DataGridFitterTests.VisibleGrids(host));
            DataGridFitterTests.AssertNoHorizontalScroll(grid);
            SaveIfAsked(host.Frame, picture);
        });
    }

    [Theory]
    [InlineData("bank", "account-window-shared")]
    [InlineData("cash", "account-window-cash")]
    public void Account_window_offers_the_stores_for_a_head_office_bank_account(string type, string picture)
    {
        var account = Head("a1", type, "Demo Cooperative Bank Current Account", Lakhs, "000111221929");
        account.SharedStores = new List<PopulatedRef> { new() { Id = "s1", Name = "Sangamner" } };
        var stores = new[] { "Sangamner", "North Franchise", "South Franchise", "A franchise store with a very long name" }
            .Select((n, i) => new Store { Id = $"s{i + 1}", Name = n }).ToList();

        InAccountWindow(account, stores, window =>
        {
            var panel = (StackPanel)window.FindName("SharePanel");
            var boxes = DataGridFitterTests.Descendants<CheckBox>(panel).ToList();
            Assert.False(((StackPanel)window.FindName("DrawerPanel")).IsVisible);
            if (type == "bank")
            {
                Assert.True(panel.IsVisible);
                Assert.Equal(new[] { true, false, false, false }, boxes.Select(b => b.IsChecked == true));
                Assert.Equal(Visibility.Collapsed, ((TextBlock)window.FindName("OwnerHint")).Visibility);
                Assert.Equal("Only head office and the ticked stores can use this account.",
                    ((TextBlock)window.FindName("ShareHint")).Text);
            }
            else
            {
                Assert.False(panel.IsVisible);
                Assert.Equal(Visibility.Visible, ((TextBlock)window.FindName("OwnerHint")).Visibility);
            }
            SaveIfAsked((FrameworkElement)window.Content, picture, window.Background);
        });
    }

    [Theory]
    [InlineData(true, false, "account-window-drawer")]
    [InlineData(false, true, "account-window-drawer-system")]
    public void Account_window_lets_head_office_share_a_stores_cash_drawer(bool shared, bool isSystem, string picture)
    {
        var account = Head("a1", "cash", "Cash in Hand", Lakhs);
        account.Store = new PopulatedRef { Id = "s1", Name = "Sangamner" };
        account.UsedByHeadOffice = shared;
        account.IsSystem = isSystem;

        InAccountWindow(account, new List<Store> { new() { Id = "s1", Name = "Sangamner" } }, window =>
        {
            var panel = (StackPanel)window.FindName("DrawerPanel");
            var tick = (CheckBox)window.FindName("DrawerCheck");
            Assert.True(panel.IsVisible);
            Assert.True(tick.IsEnabled);
            Assert.Equal(shared, tick.IsChecked);
            Assert.Equal("Head office and warehouse also use this cash drawer",
                ((TextBlock)window.FindName("DrawerText")).Text);
            Assert.Equal("Head office cash in this drawer is counted in this store's Cash Tally.",
                ((TextBlock)window.FindName("DrawerHint")).Text);
            Assert.False(((StackPanel)window.FindName("SharePanel")).IsVisible);
            AssertNothingClippedOrOverlapping((FrameworkElement)window.Content);
            SaveIfAsked((FrameworkElement)window.Content, picture, window.Background);
        });
    }

    [Theory]
    [InlineData(980)]
    [InlineData(1180)]
    public void Receive_from_branch_names_the_store_of_a_shared_drawer(int size)
    {
        var drawer = Head("drawer", "cash", "Cash in Hand", Lakhs);
        drawer.Store = new PopulatedRef { Id = "s1", Name = "SANGMNER" };
        drawer.UsedByHeadOffice = true;
        var accounts = HeadOfficeAccounts().Where(a => a.Id != "cash").Append(drawer).ToList();

        using var dialog = new Dialog(size, With(accounts));
        dialog.Host.Do(() =>
        {
            Assert.Equal("drawer", dialog.Vm.Settlement!.Legs.Single().Account!.Id);
            var shown = DataGridFitterTests.Descendants<ComboBox>(dialog.Host.Frame)
                .Single(c => c.SelectedItem is Account);
            var name = DataGridFitterTests.Descendants<TextBlock>(shown).Single(t => t.Text == "Cash in Hand · SANGMNER");
            AssertWhole(name);
            AssertReadable(dialog);
            AssertInside(dialog.Host.Frame, dialog.Single<Button>("SaveButton"));
            SaveIfAsked(dialog.Host.Frame, $"receive-shared-drawer-{size}");
        });
    }

    private static void InAccountWindow(Account account, List<Store> stores, Action<AccountWindow> check)
    {
        AccountWindow window = null!;
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = new AccountWindow(new FakeCashBankService(),
                new FakeStoreService { OnGetAll = _ => Task.FromResult(stores) },
                new FakeWarehouseService(), true, null, null, account)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false,
            };
            window.Show();
        });
        FittedViewHost.Settle();
        try { WpfStaHost.Run(() => check(window)); }
        finally { WpfStaHost.Run(() => window.Close()); }
    }

    // The type, account tail and balance of each chosen account are all there.
    private static void AssertSecondLinesWhole(FrameworkElement frame)
    {
        var boxes = DataGridFitterTests.Descendants<ComboBox>(frame).Where(c => c.SelectedItem is Account).ToList();
        Assert.NotEmpty(boxes);
        foreach (var box in boxes)
        {
            var account = (Account)box.SelectedItem;
            var parts = DataGridFitterTests.Descendants<TextBlock>(box)
                .Where(t => t.Text == account.PickerKind || t.Text == account.PickerBalance).ToList();
            Assert.Equal(2, parts.Count);
            // A UPI id may be longer than the box; a bank tail and every balance are shown whole.
            Assert.All(parts.Where(t => t.Text == account.PickerBalance || account.Type != "upi"), AssertWhole);
        }
    }

    private static void AssertWhole(TextBlock text) => Assert.True(
        POS.Client.Helpers.DataGridColumnMeasurer.TextWidth(text, text.Text) <= text.ActualWidth + 1, $"'{text.Text}' is cut");

    // ── What "fits" means ──
    private static void AssertReadable(Dialog dialog)
    {
        AssertNothingClippedOrOverlapping(dialog.Host.Frame);
        Assert.All(DataGridFitterTests.VisibleGrids(dialog.Host), DataGridFitterTests.AssertFiguresWhole);
    }

    // Texts outside tables and boxes: each is drawn whole (or ends in an ellipsis on purpose) and none covers another.
    private static void AssertNothingClippedOrOverlapping(FrameworkElement frame)
    {
        var texts = DataGridFitterTests.Descendants<TextBlock>(frame)
            .Where(t => t.IsVisible && t.ActualWidth > 0 && !Inside<DataGrid>(t) && !Inside<ComboBox>(t))
            .Select(t => (Block: t, Box: t.TransformToAncestor(frame).TransformBounds(new Rect(t.RenderSize))))
            .ToList();
        Assert.NotEmpty(texts);

        Assert.All(texts, t =>
        {
            var words = new System.Windows.Documents.TextRange(t.Block.ContentStart, t.Block.ContentEnd).Text;
            Assert.True(t.Box.Left >= -1 && t.Box.Right <= frame.ActualWidth + 1, $"'{words}' is off the side");
            if (t.Block.TextTrimming == TextTrimming.None)
                Assert.True(t.Block.DesiredSize.Width <= t.Block.ActualWidth + t.Block.Margin.Left + t.Block.Margin.Right + 1
                    && System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t.Block) == null, $"'{words}' is cut");
        });

        for (var i = 0; i < texts.Count; i++)
        for (var j = i + 1; j < texts.Count; j++)
        {
            var common = Rect.Intersect(texts[i].Box, texts[j].Box);
            Assert.True(common.IsEmpty || common.Width < 1 || common.Height < 1,
                $"'{texts[i].Block.Text}' and '{texts[j].Block.Text}' overlap at {common}");
        }
    }

    private static bool Inside<T>(DependencyObject element) where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent != null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is T) return true;
        return false;
    }

    private static void AssertInside(FrameworkElement frame, FrameworkElement element)
    {
        var box = element.TransformToAncestor(frame).TransformBounds(new Rect(element.RenderSize));
        Assert.True(box.Left >= -1 && box.Right <= frame.ActualWidth + 1 && box.Top >= -1 && box.Bottom <= frame.ActualHeight + 1,
            $"{element.Name} is at {box}, the room is {frame.ActualWidth:0} x {frame.ActualHeight:0}");
    }

    // ── Pictures ──
    private static void SaveIfAsked(FrameworkElement element, string name, Brush? background = null) =>
        Picture(name, element.ActualWidth, element.ActualHeight, drawing =>
        {
            var whole = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
            drawing.DrawRectangle(background ?? Brushes.White, null, whole);
            drawing.DrawRectangle(Still(element), null, whole);
        });

    private static void SaveDropDownIfAsked(FrameworkElement frame, ComboBox combo, FrameworkElement list, string name)
    {
        var at = combo.TransformToAncestor(frame).Transform(new Point(0, combo.ActualHeight));
        Picture(name, frame.ActualWidth, Math.Max(frame.ActualHeight, at.Y + list.ActualHeight), drawing =>
        {
            drawing.DrawRectangle(Still(frame), null, new Rect(0, 0, frame.ActualWidth, frame.ActualHeight));
            var place = new Rect(at.X, at.Y, list.ActualWidth, list.ActualHeight);
            drawing.DrawRectangle(Brushes.White, null, place);
            drawing.DrawRectangle(Still(list), null, place);
        });
    }

    private static VisualBrush Still(Visual visual) => new(visual) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };

    private static void Picture(string name, double width, double height, Action<DrawingContext> draw)
    {
        var folder = Environment.GetEnvironmentVariable("PW_RENDER_DIR");
        if (string.IsNullOrEmpty(folder)) return;
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen()) draw(drawing);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
