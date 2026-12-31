using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Billing;
using POS.Client.Tests.Help;
using POS.Client.Tests.Messaging;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Messaging;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Messaging;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Customer Contacts, the message windows and the product-wise reports, filled with invented data, laid out off screen
/// at the sizes of the shop's screens. Set PW_RENDER_DIR to also write a picture of each.
/// </summary>
public class ContactsAndProductViewTests
{
    // The room a screen leaves a view: under the title and navigation bars.
    public static TheoryData<int, int> Sizes => new() { { 1280, 640 }, { 1366, 690 }, { 1920, 1000 } };

    private static readonly UserInfo Owner = new() { Role = "super_admin", FullName = "Ramesh Kulkarni" };

    // ── Sample data ──
    private static readonly string[] Names =
    {
        "Asha Patil", "सुनीता जाधव", "Mahalaxmi Collection and General Stores", "Imran Shaikh", "", "Vaishali Deshmukh",
        "Rahul Gaikwad", "Meena Traders", "Sanjay Pawar", "Kiran Bhosale", "Nilesh Kale", "Pooja Shinde",
    };

    private static CustomerContactRow Contact(int i) => new()
    {
        Mobile = $"90000{10001 + i}", Name = Names[i % Names.Length], CustomerId = "c" + i,
        LastBillNo = (586 - i * 3).ToString(), LastSaleAt = new DateTime(2026, 12, 28).AddDays(-i * 7),
        FirstSaleAt = new DateTime(2026, 4, 5), BillCount = i % 4 + 1, TotalAmount = 1245000m / (i + 1) + (i == 3 ? 0.5m : 0),
        Due = i % 3 == 0 ? 2450m * (i + 1) : 0, Inactive = i > 8, StoreName = i % 2 == 0 ? "PERFECT MENS WEAR" : "Sangamner",
        LastBillUrl = "https://example.test/invoice/9f3a",
    };

    private static CustomerContactsResult Contacts() => new()
    {
        Rows = Enumerable.Range(0, 12).Select(Contact).ToList(), Total = 214, Page = 1, TotalPages = 5,
        Summary = new CustomerContactsSummary
        {
            Contacts = 214, Repeat = 71, Inactive = 38, Due = 184300, DueCount = 26, TotalAmount = 12456780, WalkInBills = 586,
        },
    };

    private static readonly string[] Products =
    {
        "Cotton Kurta", "Silk Saree Paithani Border", "Men's Formal Shirt Full Sleeve Checks", "Jeans Slim Fit",
        "Kids Frock", "Leggings", "Dupatta", "Cotton Kurta", "T-Shirt Round Neck", "Night Suit", "Sherwani Set", "Blouse Piece",
    };

    private static ProductSalesRow Sold(int i)
    {
        var revenue = 1845000m / (i + 1);
        var cost = i == 4 ? revenue * 1.08m : revenue * 0.71m;
        return new ProductSalesRow
        {
            ProductId = "p" + i, Name = Products[i], Code = $"P{1000 + i}", Barcode = $"89000000{10000 + i}", Mrp = 499 + i * 100,
            QtySold = 1240 / (i + 1), ReturnedQty = i % 5 == 0 ? 3 : 0, Revenue = Math.Round(revenue, 2),
            Cost = Math.Round(cost, 2), Profit = Math.Round(revenue - cost, 2), BillCount = 320 / (i + 1),
            AvgSellingPrice = 1487.90m, AvgMarginPct = i == 4 ? -8m : 29m,
        };
    }

    private static ProductPurchaseRow Opened(int i) => new()
    {
        ProductId = "p" + i, Name = Products[i], Code = $"P{1000 + i}", Barcode = $"89000000{10000 + i}", Mrp = 499 + i * 100,
        QtyPurchased = 2400 / (i + 1), PurchaseAmount = 1845000m / (i + 1), AvgRate = 768.75m, Source = "opening",
    };

    private static CustomerContactsReportViewModel ContactsViewModel()
    {
        var service = new FakeContactsService { Answer = _ => Task.FromResult(Contacts()) };
        return new CustomerContactsReportViewModel(service, new FakeClipboard(), new FakeMessageDialogs(), new FakeStatements(),
            new FakeFinancialYears(), new FakeStoreService(), new FakeAuth(Owner), new FakePermissions(true), new NoopExporter());
    }

    private static ProductSalesReportViewModel SalesViewModel() => new(
        new FakeAnalytics { Sales = Enumerable.Range(0, 12).Select(Sold).ToList() }, new FakeProductReports(),
        Stub<ISalesService>.Of(), Stub<IPurchaseService>.Of(), new FakeFinancialYears(), new FakeStoreService(),
        new FakeAuth(Owner), new FakePermissions(true), new NoopExporter());

    private static ProductPurchaseReportViewModel PurchaseViewModel() => new(
        new FakeAnalytics { Opening = Enumerable.Range(0, 12).Select(Opened).ToList() },
        new FakeProductReports { Summary = new ProductPurchaseSummary { OpeningQty = 7448, OpeningAmount = 5725400 } },
        Stub<ISalesService>.Of(), Stub<IPurchaseService>.Of(), new FakeFinancialYears(), new FakeStoreService(),
        new FakeAuth(Owner), new FakePermissions(true), new NoopExporter());

    // ── Screens ──
    [Theory, MemberData(nameof(Sizes))]
    public void CustomerContacts_Fits(int width, int height)
    {
        var vm = ContactsViewModel();
        using var host = new FittedViewHost(() => new CustomerContactsReportView(vm), width, height);
        host.Do(() =>
        {
            vm.Rows[0].IsSelected = true;
            vm.Rows[2].IsSelected = true;
        });
        host.Do(() =>
        {
            AssertGridFits(host);
            foreach (var name in new[] { "Tiles", "SegmentBar", "MessageSelectedButton", "WalkInLine" })
                AssertInside(host, (FrameworkElement)host.Content.FindName(name), name);
            ViewPicture.Save(host.Frame, $"contacts-{width}");
        });
    }

    [Theory, MemberData(nameof(Sizes))]
    public void ProductSales_Fits_AndTotalsSitUnderTheirColumns(int width, int height)
    {
        var vm = SalesViewModel();
        using var host = new FittedViewHost(() => new ProductSalesReportView(vm), width, height);
        host.Do(() =>
        {
            var grid = AssertGridFits(host);
            AssertTotalsAligned(host, grid);
            ViewPicture.Save(host.Frame, $"product-sales-{width}");
        });
    }

    [Theory, MemberData(nameof(Sizes))]
    public void ProductPurchase_HintThenOpeningStock(int width, int height)
    {
        var vm = PurchaseViewModel();
        using var host = new FittedViewHost(() => new ProductPurchaseReportView(vm), width, height);
        host.Do(() =>
        {
            var hint = (FrameworkElement)host.Content.FindName("OpeningHintPanel");
            Assert.True(hint.IsVisible);
            Assert.False(((FrameworkElement)host.Content.FindName("TotalRow")).IsVisible);
            AssertInside(host, hint, "hint");
            ViewPicture.Save(host.Frame, $"product-purchase-empty-{width}");
        });
        host.Do(() => vm.SelectSourceCommand.Execute("opening"));
        host.Do(() =>
        {
            Assert.False(((FrameworkElement)host.Content.FindName("OpeningHintPanel")).IsVisible);
            var grid = AssertGridFits(host);
            AssertTotalsAligned(host, grid);
            ViewPicture.Save(host.Frame, $"product-purchase-opening-{width}");
        });
    }

    [Fact]
    public void ProductPurchase_BothSources_Fits_At1280()
    {
        var reports = new FakeAnalytics { Purchases = Enumerable.Range(0, 12).Select(Opened).ToList() };
        var vm = new ProductPurchaseReportViewModel(reports, new FakeProductReports(), Stub<ISalesService>.Of(),
            Stub<IPurchaseService>.Of(), new FakeFinancialYears(), new FakeStoreService(), new FakeAuth(Owner),
            new FakePermissions(true), new NoopExporter());
        using var host = new FittedViewHost(() => new ProductPurchaseReportView(vm), 1280, 640);
        host.Do(() => vm.SelectSourceCommand.Execute("all"));
        host.Do(() =>
        {
            var grid = AssertGridFits(host);
            AssertTotalsAligned(host, grid);
        });
    }

    // ── Windows ──
    private static MessageRecipient Recipient(int i) => Contact(i).ToRecipient();

    private static MessageComposerViewModel Composer(params MessageRecipient[] people) => new(
        people, new FakeTemplates(), new FakeLinks(), new FakeClipboard(), new CountingReminders(), new FakePermissions(true),
        "Perfect Wholesaler");

    [Fact]
    public void MessageWindow_OnePerson()
    {
        var vm = Composer(Recipient(0));
        ShowWindow(() => new MessageWindow(vm), 1040, 640, "message-one", window =>
        {
            foreach (var name in new[] { "OpenButton", "CopyButton", "ReminderButton", "MessageBox", "PreviewText" })
                AssertShown((FrameworkElement)window.FindName(name), window, name);
        });
    }

    [Fact]
    public void MessageWindow_Queue_AtItsSmallestSize()
    {
        var vm = Composer(Enumerable.Range(0, 12).Select(Recipient).ToArray());
        ShowWindow(() => new MessageWindow(vm), 1040, 640, "message-queue", window =>
        {
            foreach (var name in new[] { "OpenButton", "SkipButton", "QueueList", "ProgressText" })
                AssertShown((FrameworkElement)window.FindName(name), window, name);
        }, before: () =>
        {
            vm.OpenCommand.Execute(null);
            vm.SkipCommand.Execute(null);
        });
        ShowWindow(() => new MessageWindow(vm), 880, 540, "message-queue-small", window =>
        {
            foreach (var name in new[] { "OpenButton", "SkipButton", "CopyButton", "MessageBox" })
                AssertShown((FrameworkElement)window.FindName(name), window, name);
        });
    }

    [Fact]
    public void TemplateEditor()
    {
        var editor = new MessageTemplateEditorViewModel(new FakeTemplates(), null)
        {
            Name = "Diwali offer",
            Body = "नमस्कार {name},\nDiwali offer at {store} 🎉 - {business}",
        };
        ShowWindow(() => new MessageTemplateWindow(editor), 620, 480, "template-editor", window =>
        {
            foreach (var name in new[] { "NameBox", "BodyBox" })
                AssertShown((FrameworkElement)window.FindName(name), window, name);
        });
    }

    [Theory]
    [InlineData(1100, 660, "product-details")]
    [InlineData(900, 520, "product-details-small")]
    public void ProductDetails(int width, int height, string picture)
    {
        var detail = new ProductDetail
        {
            Product = new() { Name = "Cotton Kurta", Code = "P1000", Barcode = "8900000010000", Mrp = 499 },
            Totals = new()
            {
                QtySold = 1240, Revenue = 1845000, Cost = 1309950, Profit = 535050, AvgMarginPct = 29,
                AvgSellingPrice = 1487.90m, ReturnedQty = 3, BillCount = 320,
            },
            ByStore = new()
            {
                new() { Name = "PERFECT WHOLESALER SANGAMNER", Qty = 800, Amount = 1190000 },
                new() { Name = "Central Warehouse", Qty = 440, Amount = 655000 },
            },
            ByDay = Enumerable.Range(1, 14).Select(d => new ProductDetailDay
                { Date = new DateTime(2026, 12, d), Qty = 20 + d * 7 % 40, Amount = 30000 + d * 900 }).ToList(),
            Bills = Enumerable.Range(0, 18).Select(i => new ProductDetailBill
            {
                Id = "b" + i, No = (586 - i).ToString(), Date = new DateTime(2026, 12, 28).AddDays(-i), Source = "sale",
                Party = Names[i % Names.Length].Length == 0 ? "Walk-in" : Names[i % Names.Length], Qty = i % 5 + 1,
                Rate = 1487.90m, Amount = (i % 5 + 1) * 1487.90m,
            }).ToList(),
        };
        var vm = new ProductDetailViewModel(true, "Cotton Kurta", "01-04-2026 to 31-12-2026   ·   All Stores",
            () => Task.FromResult(detail), Stub<ISalesService>.Of(), Stub<IPurchaseService>.Of());

        ShowWindow(() => new ProductDetailWindow(vm), width, height, picture, window =>
        {
            foreach (var name in new[] { "GroupsGrid", "BillsGrid" })
            {
                var grid = (DataGrid)window.FindName(name);
                AssertShown(grid, window, name);
                DataGridFitterTests.AssertNoHorizontalScroll(grid);
                DataGridFitterTests.AssertFiguresWhole(grid);
            }
        });
    }

    // ── What "fits" means ──
    private static DataGrid AssertGridFits(FittedViewHost host)
    {
        var grid = Assert.Single(DataGridFitterTests.VisibleGrids(host));
        DataGridFitterTests.AssertNoHorizontalScroll(grid);
        DataGridFitterTests.AssertFiguresWhole(grid);
        // Column headers are whole too.
        Assert.All(DataGridFitterTests.Descendants<DataGridColumnHeader>(grid).Where(h => h.Content is string { Length: > 0 }),
            header =>
            {
                var text = DataGridFitterTests.Descendants<TextBlock>(header).FirstOrDefault();
                if (text == null || text.TextWrapping == TextWrapping.Wrap) return;
                Assert.True(DataGridColumnMeasurer.TextWidth(text, text.Text) <= header.ActualWidth + 1,
                    $"header '{text.Text}' is cut at {header.ActualWidth:0}");
            });
        return grid;
    }

    private static void AssertTotalsAligned(FittedViewHost host, DataGrid grid)
    {
        var row = (Border)host.Content.FindName("TotalRow");
        var cells = ((StackPanel)row.Child).Children.OfType<TextBlock>().ToList();
        var columns = grid.Columns.OrderBy(c => c.DisplayIndex).ToList();
        for (var i = 0; i < cells.Count; i++)
        {
            if (columns[i].Visibility != Visibility.Visible) continue;
            Assert.True(Math.Abs(cells[i].ActualWidth - columns[i].ActualWidth) < 1,
                $"total under {columns[i].Header}: {cells[i].ActualWidth:0} for {columns[i].ActualWidth:0}");
            if (cells[i].Text.Length > 0)
                Assert.True(DataGridColumnMeasurer.TextWidth(cells[i], cells[i].Text) + 12 <= cells[i].ActualWidth + 1,
                    $"total '{cells[i].Text}' is cut at {cells[i].ActualWidth:0}");
        }
        AssertInside(host, row, "total row");
    }

    private static void AssertInside(FittedViewHost host, FrameworkElement element, string name)
    {
        Assert.True(element.IsVisible && element.ActualWidth > 0, $"{name} is not shown");
        var box = element.TransformToAncestor(host.Frame).TransformBounds(new Rect(element.RenderSize));
        Assert.True(box.Left >= -1 && box.Top >= -1 && box.Right <= host.Frame.ActualWidth + 1
                    && box.Bottom <= host.Frame.ActualHeight + 1, $"{name} is outside the screen: {box}");
    }

    private static void AssertShown(FrameworkElement element, Window window, string name)
    {
        var content = (FrameworkElement)window.Content;
        Assert.True(element.IsVisible && element.ActualWidth > 0 && element.ActualHeight > 0, $"{name} is not shown");
        var box = element.TransformToAncestor(content).TransformBounds(new Rect(element.RenderSize));
        Assert.True(box.Right <= content.ActualWidth + 1 && box.Bottom <= content.ActualHeight + 1,
            $"{name} is cut off: {box} in {content.ActualWidth:0}x{content.ActualHeight:0}");
    }

    // A window of the app, shown far off screen with the app's resources.
    private static void ShowWindow(Func<Window> build, int width, int height, string picture, Action<Window> check,
        Action? before = null)
    {
        WpfStaHost.Drain();
        Window window = null!;
        WpfStaHost.Run(() =>
        {
            DataGridFitter.Attach();
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            window = build();
            // Without a frame, sized to the room a framed window of that size leaves its content.
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.MinWidth = window.MinHeight = 0;
            window.Width = width - SystemParameters.ResizeFrameVerticalBorderWidth * 2;
            window.Height = height - SystemParameters.WindowCaptionHeight - SystemParameters.ResizeFrameHorizontalBorderHeight * 2;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -8000;
            window.Top = -8000;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();
        });
        try
        {
            FittedViewHost.Settle();
            if (before != null) WpfStaHost.Run(before);
            FittedViewHost.Settle();
            WpfStaHost.Run(() =>
            {
                // The whole window, so that its background and the margins of its content are in the picture.
                ViewPicture.Save(window, picture);
                check(window);
            });
        }
        finally
        {
            WpfStaHost.Run(window.Close);
            WpfStaHost.Drain();
        }
    }
}
