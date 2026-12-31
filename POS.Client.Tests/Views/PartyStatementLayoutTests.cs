using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Reports;
using Xunit;
using static POS.Client.Tests.Reports.PartyStatementFixture;

namespace POS.Client.Tests.Views;

/// <summary>
/// Party Statement with lakh figures at the sizes the shop uses (1280x720, 1366x768 and 1920x1000 screens, less the
/// app's own bars). Set PW_RENDER_DIR to save the pictures and look at them by eye.
/// </summary>
public class PartyStatementLayoutTests
{
    private const decimal Opening = 3328748m;
    private const decimal Paid = 340658m;

    public static IEnumerable<object[]> Screens => new[]
    {
        new object[] { 1280, 640 }, new object[] { 1366, 690 }, new object[] { 1920, 920 },
    };

    private static readonly string[] Names =
    {
        "Asha Garments", "Bharat Cloth Stores", "Chetan Traders", "Deepak Fashion House with a very long trade name",
        "Ekta Collection", "Fine Wear", "Gauri Saree Centre", "Hari Om Emporium", "Indira Textiles", "Jay Readymades",
        "Kiran Dresses", "Laxmi Vastra Bhandar", "Mahesh Uniforms", "Neha Boutique",
    };

    private static FakePartyLedgers Customers() => new()
    {
        OnAccounts = q => Task.FromResult(Page(q, Names.Select((n, i) => Customer($"c{i}", n,
            i == 4 ? "" : $"90000000{i:00}", i switch { 2 => 0m, 5 => -1500m, 0 => 1245680.50m, _ => 1800m * i }))
            .ToList(), 214)),
        OnLedger = (_, _, _) => Task.FromResult(CustomerLedger()),
    };

    private static LedgerVoucher Line(int day, string type, string particulars, string no, decimal debit, decimal credit,
        decimal balance, string? source = null) => new()
    {
        Date = $"2026-12-{day:00}", VchType = type, Particulars = particulars, VchNo = no, Debit = debit, Credit = credit,
        Balance = balance, BalanceSide = "Dr", SourceType = source, SourceId = source == null ? null : $"{source}-{no}",
    };

    private static List<LedgerItem> Items() => new()
    {
        new() { Name = "Cotton shirt, full sleeve, checks (assorted sizes)", Qty = 120, Unit = "Pcs", Rate = 450m, DiscountPercent = 5m, TaxPercent = 5m, TaxAmount = 2565m, Value = 53865m },
        new() { Name = "Denim jeans", Qty = 60, FreeQty = 2, Unit = "Pcs", Rate = 1150m, TaxPercent = 12m, TaxAmount = 8280m, Value = 77280m, Description = "Winter lot" },
        new() { Name = "Kurta set", Qty = 24, Unit = "Set", Rate = 1380m, TaxPercent = 5m, TaxAmount = 1656m, Value = 34776m },
    };

    private static PartyLedger CustomerLedger()
    {
        var bill = Line(3, "Sales", "Sales bill", "1042", 165921m, 0m, 1165921m, "sale");
        bill.Items = Items();
        bill.Breakup = new()
        {
            new() { Label = "Taxable value", Amount = 153420m }, new() { Label = "GST", Amount = 12501m },
            new() { Label = "Total", Amount = 165921m },
        };
        var receipt = Line(5, "Receipt", "Payment received against bill 1042", "R-211", 0m, 90000m, 1075921m, "payment");
        receipt.Method = "bank";
        receipt.AccountName = "Demo Cooperative Bank Current Account";
        receipt.PaidBy = "Sunita";
        var second = Line(11, "Sales", "Sales bill", "1067", 214759.50m, 0m, 1290680.50m, "sale");
        second.Items = Items();
        var returned = Line(14, "Credit Note", "Goods returned", "SR-31", 0m, 15000m, 1275680.50m, "sale_return");
        returned.Items = Items();
        var cash = Line(20, "Receipt", "Payment received", "R-236", 0m, 30000m, 1245680.50m, "payment");
        cash.Method = "cash";
        cash.AccountName = "Cash in Hand";
        cash.PaidBy = "Sunita";
        return new PartyLedger
        {
            Party = new PartyLedgerParty
            {
                PartyId = "c0", Type = "customer", Name = Names[0], Mobile = "9000000000", Gstin = "27ABCDE1234F1Z5",
                Address = "Shop 14, Market Yard Road, near the old bus stand, Demo City 400001",
            },
            OpeningBalance = 1000000m,
            Vouchers = { bill, receipt, second, returned, cash },
            Totals = new LedgerTotals { Debit = 380680.50m, Credit = 135000m },
            ClosingBalance = 1245680.50m,
        };
    }

    private static FakePartyLedgers Suppliers()
    {
        var paid = new LedgerVoucher
        {
            Date = "2026-12-18", VchType = "Payment", Particulars = "Payment made", VchNo = "P-58", Debit = Paid,
            Balance = Opening - Paid, BalanceSide = "Cr", Method = "bank", AccountName = "Demo Cooperative Bank Current Account",
            PaidBy = "Head Office", SourceType = "payment", SourceId = "p58",
        };
        return new FakePartyLedgers
        {
            OnAccounts = q => Task.FromResult(Page(q, q.Kind == "supplier"
                ? new List<PartyAccountRow>
                {
                    Supplier("s1", "Demo Weaving Mills Private Limited", "9100000001", Opening - Paid),
                    Supplier("s2", "Sample Yarn Agency", "9100000002", 125400m),
                    Supplier("s3", "Test Button House", "", -4200m),
                }
                : new List<PartyAccountRow>())),
            OnLedger = (_, _, _) => Task.FromResult(new PartyLedger
            {
                Party = new PartyLedgerParty
                {
                    PartyId = "s1", Type = "supplier", Name = "Demo Weaving Mills Private Limited", Mobile = "9100000001",
                    Gstin = "27AAAAA0000A1Z5",
                },
                OpeningBalance = Opening,
                Vouchers = { paid },
                Totals = new LedgerTotals { Debit = Paid },
                ClosingBalance = Opening - Paid,
            }),
        };
    }

    private sealed class Screen : IDisposable
    {
        public FittedViewHost Host { get; }
        public PartyStatementViewModel Vm { get; }

        public Screen(FakePartyLedgers ledgers, int width, int height)
        {
            Vm = ViewModel(ledgers);
            Vm.MessageRequested += _ => { }; // the message window is attached: its button takes room
            Host = new FittedViewHost(() => new PartyStatementView(Vm), width, height);
        }

        public T Named<T>(string name) where T : FrameworkElement =>
            DataGridFitterTests.Descendants<T>(Host.Frame).Single(e => e.Name == name);

        public DataGrid Ledger => DataGridFitterTests.VisibleGrids(Host).First(g => g.Name == "Lines");

        public void Dispose() => Host.Dispose();
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Customers_with_an_open_bill_fit_without_sideways_scrolling(int width, int height)
    {
        using var screen = new Screen(Customers(), width, height);
        screen.Host.Do(() => screen.Ledger.SelectedIndex = 0);
        screen.Host.Do(() =>
        {
            var grids = DataGridFitterTests.VisibleGrids(screen.Host);
            ViewPicture.Save(screen.Host.Frame, $"customers-open-bill-{width}");
            Assert.Equal(2, grids.Count); // the ledger and the items of the open bill
            Assert.All(grids, DataGridFitterTests.AssertNoHorizontalScroll);
            Assert.All(grids, DataGridFitterTests.AssertFiguresWhole);
            AssertLedgerKeepsRoom(screen);
            AssertFiguresOfTiles(screen);
            AssertActionsInside(screen, "SettleButton", "MessageButton");
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void Supplier_with_a_large_opening_balance_reads_as_in_the_books(int width, int height)
    {
        using var screen = new Screen(Suppliers(), width, height);
        screen.Host.Do(() => screen.Vm.SelectKindCommand.Execute(screen.Vm.KindChips[1]));
        screen.Host.Do(() =>
        {
            Assert.Equal("₹ 33,28,748.00 Cr", screen.Named<TextBlock>("OpeningValue").Text);
            Assert.Equal("₹ 3,40,658.00", screen.Named<TextBlock>("SettledValue").Text);
            Assert.Equal("₹ 29,88,090.00 Cr", screen.Named<TextBlock>("ClosingValue").Text);
            var grid = screen.Ledger;
            DataGridFitterTests.AssertNoHorizontalScroll(grid);
            DataGridFitterTests.AssertFiguresWhole(grid);
            // Indian grouping in the lines too.
            var texts = DataGridFitterTests.Descendants<TextBlock>(grid).Select(t => t.Text).ToList();
            Assert.Contains("3,40,658.00", texts);
            Assert.Contains("29,88,090.00 Cr", texts);
            AssertFiguresOfTiles(screen);
            AssertActionsInside(screen, "SettleButton", "MessageButton");
            ViewPicture.Save(screen.Host.Frame, $"supplier-opening-{width}");
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void An_empty_list_says_so(int width, int height)
    {
        using var screen = new Screen(new FakePartyLedgers(), width, height);
        screen.Host.Do(() =>
        {
            Assert.Contains("No customers yet.", Texts(screen));
            Assert.Contains("Choose an account on the left to see its statement.", Texts(screen));
            ViewPicture.Save(screen.Host.Frame, $"empty-list-{width}");
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_ledger_error_is_shown_with_a_retry(int width, int height)
    {
        var ledgers = Customers();
        ledgers.OnLedger = (_, _, _) => throw new InvalidOperationException(
            "The server did not answer in time. Check the internet connection and try again.");
        using var screen = new Screen(ledgers, width, height);
        screen.Host.Do(() =>
        {
            Assert.Contains("The statement could not be loaded", Texts(screen));
            Assert.Equal("—", screen.Named<TextBlock>("ClosingValue").Text);
            ViewPicture.Save(screen.Host.Frame, $"error-{width}");
        });
    }

    [Fact]
    public void A_list_error_is_shown_not_an_empty_list()
    {
        var ledgers = new FakePartyLedgers
        {
            OnAccounts = _ => throw new InvalidOperationException("The server did not answer in time."),
        };
        using var screen = new Screen(ledgers, 1280, 640);
        screen.Host.Do(() =>
        {
            Assert.Contains("The list could not be loaded", Texts(screen));
            ViewPicture.Save(screen.Host.Frame, "error-list-1280");
        });
    }

    [Fact]
    public void The_deep_link_window_size_fits_too()
    {
        using var screen = new Screen(Customers(), 1224, 681);
        screen.Host.Do(() => screen.Ledger.SelectedIndex = 0);
        screen.Host.Do(() =>
        {
            Assert.All(DataGridFitterTests.VisibleGrids(screen.Host), DataGridFitterTests.AssertNoHorizontalScroll);
            ViewPicture.Save(screen.Host.Frame, "window-1224");
        });
    }

    private static List<string> Texts(Screen screen) => DataGridFitterTests.Descendants<TextBlock>(screen.Host.Frame)
        .Where(t => t.IsVisible).Select(t => t.Text).ToList();

    private static void AssertLedgerKeepsRoom(Screen screen) =>
        Assert.True(screen.Ledger.ActualHeight >= 250, $"ledger is only {screen.Ledger.ActualHeight:0} high");

    // The four headline figures are drawn whole.
    private static void AssertFiguresOfTiles(Screen screen)
    {
        foreach (var name in new[] { "OpeningValue", "BilledValue", "SettledValue", "ClosingValue", "PartyNameText" })
        {
            var text = screen.Named<TextBlock>(name);
            Assert.True(DataGridColumnMeasurer.TextWidth(text, text.Text) <= text.ActualWidth + 1
                || text.TextTrimming != TextTrimming.None, $"'{text.Text}' is cut");
        }
    }

    private static void AssertActionsInside(Screen screen, params string[] buttons)
    {
        var frame = screen.Host.Frame;
        foreach (var button in buttons.Select(screen.Named<Button>))
        {
            var box = button.TransformToAncestor(frame).TransformBounds(new Rect(button.RenderSize));
            Assert.True(button.IsVisible && box.Right <= frame.ActualWidth + 1, $"{button.Name} is at {box}");
        }
    }
}
