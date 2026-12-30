using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels;
using POS.Client.Views.Cash;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The automatic column fit, on real screens shown off screen.</summary>
public class DataGridFitterTests
{
    private const string LongName = "Shri Ganesh Collection and General Stores Sangamner";
    private const decimal LargeAmount = 8861375.00m;

    // ── Helpers ─────────────────────────────────────────────────────────────

    internal static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    internal static List<DataGrid> VisibleGrids(FittedViewHost host) =>
        Descendants<DataGrid>(host.Frame).Where(g => g.IsVisible && g.ActualWidth > 0).ToList();

    private static List<double> Widths(DataGrid grid) => grid.Columns.Select(c => c.ActualWidth).ToList();

    private static DataGridColumn Column(DataGrid grid, string header) =>
        grid.Columns.Single(c => c.Header as string == header);

    internal static void AssertNoHorizontalScroll(DataGrid grid)
    {
        var viewer = Descendants<ScrollViewer>(grid).First();
        Assert.True(viewer.ExtentWidth <= viewer.ViewportWidth + 1,
            $"columns {viewer.ExtentWidth:0} > room {viewer.ViewportWidth:0}: " + string.Join(", ",
                grid.Columns.Where(c => c.Visibility == Visibility.Visible).Select(c => $"{c.Header} {c.ActualWidth:0}")));
    }

    // Amounts, dates and numbers in the cells are on one line, in full.
    internal static void AssertFiguresWhole(DataGrid grid)
    {
        var figures = Descendants<DataGridCell>(grid).SelectMany(Descendants<TextBlock>)
            .Where(t => t.IsVisible && DataGridColumnMeasurer.IsFigure(t.Text)).ToList();
        Assert.NotEmpty(figures);
        Assert.All(figures, text =>
        {
            var needed = DataGridColumnMeasurer.TextWidth(text, text.Text);
            Assert.True(text.ActualWidth + 1 >= needed, $"'{text.Text}' needs {needed:0}, has {text.ActualWidth:0}");
            Assert.True(text.ActualHeight < text.FontSize * 2, $"'{text.Text}' wrapped");
        });
    }

    private static CreditStatementRow CreditRow(int i)
    {
        var row = CreditData.Row("customer", key: "c~" + i, outstanding: LargeAmount);
        row.Name = i % 2 == 0 ? LongName : "Mahalaxmi Traders";
        row.Mobile = "9876543210";
        return row;
    }

    private static Account CashAccount(int i, string name, string store) => new()
    {
        Id = "a" + i, Type = "bank", Name = name, BankName = "HDFC Bank", AccountNumber = "50200012345678",
        Store = new PopulatedRef { Id = store, Name = store }, CurrentBalance = LargeAmount,
    };

    private static (FittedViewHost Host, CashBankViewModel Vm) CashBank(double width, int accounts = 7)
    {
        CashBankViewModel vm = null!;
        var host = new FittedViewHost(() =>
        {
            vm = new CashBankViewModel(null!, null!, null!, new CreditPermissions(superAdmin: true), null!, null!, null!)
            {
                IsSuperAdmin = true,
            };
            return new CashBankView(vm);
        }, width, 700);
        host.Do(() =>
        {
            for (var i = 0; i < accounts; i++)
            {
                var store = i % 2 == 0 ? "PERFECT WHOLESALER LEDIES WEAR" : "PERFECT WHOLESALER SANGAMNER";
                vm.Accounts.Add(CashAccount(i, store + " Cash", store));
            }
        });
        return (host, vm);
    }

    // Any report view, its services left out, with rows of its own row type filled with long values.
    private static FittedViewHost Report(Type viewType, double width)
    {
        object vm = null!;
        var host = new FittedViewHost(() =>
        {
            var view = viewType.GetConstructors().Single();
            var vmType = view.GetParameters()[0].ParameterType;
            var ctor = vmType.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            vm = ctor.Invoke(ctor.GetParameters().Select(p =>
                p.ParameterType == typeof(IPermissionService) ? new CreditPermissions(superAdmin: true)
                : p.ParameterType == typeof(IAuthService) ? (object)new FakeAuth(new UserInfo())
                : null).ToArray());
            return (FrameworkElement)view.Invoke(view.GetParameters().Select((_, i) => i == 0 ? vm : null).ToArray());
        }, width, 700);

        host.Do(() =>
        {
            foreach (var grid in VisibleGrids(host))
            {
                if (BindingOperations.GetBinding(grid, ItemsControl.ItemsSourceProperty)?.Path.Path is not { } path) continue;
                if (vm.GetType().GetProperty(path)?.GetValue(vm) is not IList rows) continue;
                var rowType = rows.GetType().GetGenericArguments()[0];
                for (var i = 0; i < 8; i++) rows.Add(SampleRows.Fill(rowType, LongSample));
            }
        });
        return host;
    }

    private static object? LongSample(Type owner, string name, Type kind) =>
        kind == typeof(string) ? LongName
        : kind == typeof(decimal) ? LargeAmount
        : kind == typeof(double) ? (double)LargeAmount
        : kind == typeof(int) ? 12
        : kind == typeof(DateTime) ? new DateTime(2026, 12, 30, 17, 45, 0)
        : null;

    // ── Report grids ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(typeof(SaleReturnReportView))]
    [InlineData(typeof(SalesReportView))]
    [InlineData(typeof(PurchaseReportView))]
    [InlineData(typeof(FranchiseReportView))]
    [InlineData(typeof(WarehouseSaleReportView))]
    [InlineData(typeof(ProductSalesReportView))]
    [InlineData(typeof(ProductPurchaseReportView))]
    [InlineData(typeof(TransferReportView))]
    [InlineData(typeof(SalespersonReportView))]
    [InlineData(typeof(CustomerContactsReportView))]
    [InlineData(typeof(InventoryReportView))]
    public void ReportGrid_At1280_DoesNotScrollSideways_AndKeepsFiguresWhole(Type view)
    {
        using var host = Report(view, 1280);
        host.Do(() =>
        {
            var grids = VisibleGrids(host).Where(g => g.Items.Count > 0).ToList();
            Assert.NotEmpty(grids);
            Assert.All(grids, grid =>
            {
                AssertNoHorizontalScroll(grid);
                AssertFiguresWhole(grid);
            });
        });
    }

    [Fact]
    public void CreditStatement_RowsThatArriveLate_GiveActionsTheRoomOfItsButtons()
    {
        var answer = new TaskCompletionSource<CreditStatementResult>();
        var service = new FakeCreditStatement { OnGet = _ => answer.Task };
        POS.Client.ViewModels.Reports.CreditStatementViewModel vm = null!;
        using var host = new FittedViewHost(() =>
        {
            vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
            var view = new CreditStatementView(vm, null!);
            vm.RefreshCommand.Execute(null);
            return view;
        }, 1280, 700);

        Thread.Sleep(300);
        answer.SetResult(CreditData.Result(Enumerable.Range(0, 30).Select(CreditRow).ToArray()));
        Thread.Sleep(200);
        FittedViewHost.Settle();

        host.Do(() =>
        {
            var grid = (DataGrid)host.Content.FindName("AccountsGrid");
            Assert.Equal(30, grid.Items.Count);
            var buttons = Descendants<POS.Client.Views.Reports.Controls.ReportRowActions>(grid).Select(a => a.DesiredSize.Width).ToList();
            Assert.NotEmpty(buttons);
            Assert.True(Column(grid, "Actions").ActualWidth >= buttons.Max(),
                $"actions {Column(grid, "Actions").ActualWidth} < buttons {buttons.Max()}");
            AssertNoHorizontalScroll(grid);
            AssertFiguresWhole(grid);
        });
    }

    // ── Cash & Bank: text follows its content and wraps ─────────────────────

    [Theory]
    [InlineData(1707)]
    [InlineData(1280)]
    [InlineData(900)]
    public void CashBank_NamesAreReadInFull_AndRowsGrowWhenTheyWrap(double width)
    {
        var (host, _) = CashBank(width);
        using var shown = host;
        host.Do(() =>
        {
            var grid = VisibleGrids(host).Single();
            AssertNoHorizontalScroll(grid);
            AssertFiguresWhole(grid);

            var names = Descendants<DataGridCell>(grid)
                .Where(c => c.Column.Header as string is "Account" or "Details" or "Belongs to")
                .SelectMany(Descendants<TextBlock>).ToList();
            Assert.NotEmpty(names);
            Assert.All(names, text =>
            {
                Assert.Equal((TextWrapping.Wrap, TextTrimming.None), (text.TextWrapping, text.TextTrimming));
                var cell = Ancestor<DataGridCell>(text);
                Assert.True(cell.ActualHeight + 0.5 >= text.ActualHeight, $"'{text.Text}' is taller than its row");
                if (width == 900) return;
                Assert.True(text.ActualWidth + 1 >= DataGridColumnMeasurer.TextWidth(text, text.Text), $"'{text.Text}' wrapped");
            });
            if (width == 900) Assert.True(Descendants<DataGridRow>(grid).Max(r => r.ActualHeight) > 34, "no row grew");

            // Cells are centred in the row, and a header lines up with its cells.
            var first = names[0];
            var centre = first.TranslatePoint(new Point(0, first.ActualHeight / 2), Ancestor<DataGridRow>(first)).Y;
            Assert.InRange(centre, Ancestor<DataGridRow>(first).ActualHeight / 2 - 2, Ancestor<DataGridRow>(first).ActualHeight / 2 + 2);
            var headers = Descendants<DataGridColumnHeader>(grid).Where(h => h.Column != null)
                .ToDictionary(h => (string)h.Column.Header, h => h.HorizontalContentAlignment);
            Assert.Equal(HorizontalAlignment.Left, headers["Account"]);
            Assert.Equal(HorizontalAlignment.Right, headers["Balance"]);
        });
    }

    private static T Ancestor<T>(DependencyObject element) where T : DependencyObject
    {
        var node = element;
        while (node is not T) node = VisualTreeHelper.GetParent(node);
        return (T)node;
    }

    [Fact]
    public void FiveHundredRows_StayVirtualized_AndTheGridSettles()
    {
        var (host, _) = CashBank(1280, accounts: 500);
        using var shown = host;
        var layouts = 0;
        EventHandler count = (_, _) => layouts++;
        DataGrid grid = null!;
        host.Do(() =>
        {
            grid = VisibleGrids(host).Single();
            Assert.InRange(Descendants<DataGridRow>(grid).Count(), 1, 60);
        });

        host.Do(() => grid.ScrollIntoView(grid.Items[499]));
        List<double> before = null!;
        host.Do(() => before = Widths(grid));
        WpfStaHost.Run(() => grid.LayoutUpdated += count);
        FittedViewHost.Settle();
        FittedViewHost.Settle();

        host.Do(() =>
        {
            grid.LayoutUpdated -= count;
            Assert.True(layouts < 10, $"{layouts} layout passes on an idle grid");
            Assert.Equal(before, Widths(grid));
            Assert.InRange(Descendants<DataGridRow>(grid).Count(), 1, 60);
            AssertFiguresWhole(grid);
        });
    }

    // ── Resizing, dragging, hidden columns ──────────────────────────────────

    [Fact]
    public void NarrowerThenWider_GivesTheSameWidthsBack()
    {
        var (host, _) = CashBank(1600);
        using var shown = host;
        DataGrid grid = null!;
        List<double> wide = null!;
        host.Do(() => wide = Widths(grid = VisibleGrids(host).Single()));

        host.Resize(900);
        host.Do(() => Assert.True(grid.Columns.Sum(c => c.ActualWidth) < 900));
        host.Resize(1600);

        host.Do(() => Assert.Equal(wide, Widths(grid)));
    }

    [Fact]
    public void AColumnTheUserDragged_IsKept()
    {
        var (host, _) = CashBank(1600);
        using var shown = host;
        DataGrid grid = null!;
        host.Do(() => Column(grid = VisibleGrids(host).Single(), "Details").Width = 222);

        host.Resize(1280);
        host.Do(() => Assert.Equal(222, Column(grid, "Details").ActualWidth));
        host.Resize(1600);
        host.Do(() =>
        {
            Assert.Equal(222, Column(grid, "Details").ActualWidth);
            AssertNoHorizontalScroll(grid);
        });
    }

    [Fact]
    public void AColumnShownLater_IsFittedIn()
    {
        var (host, _) = CashBank(1280);
        using var shown = host;
        DataGrid grid = null!;
        host.Do(() => Column(grid = VisibleGrids(host).Single(), "Belongs to").Visibility = Visibility.Collapsed);
        host.Do(() => AssertNoHorizontalScroll(grid));
        host.Do(() => Column(grid, "Belongs to").Visibility = Visibility.Visible);

        host.Do(() =>
        {
            AssertNoHorizontalScroll(grid);
            Assert.True(Column(grid, "Belongs to").ActualWidth > 150);
        });
    }

    // ── Editable (billing) grids ────────────────────────────────────────────

    private sealed class Line
    {
        public string Name { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    private static FittedViewHost Billing(ObservableCollection<Line> lines, double width, out Func<DataGrid> grid,
        bool readOnlyCart = false)
    {
        DataGrid built = null!;
        grid = () => built;
        return new FittedViewHost(() =>
        {
            built = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, RowHeight = 28, ItemsSource = lines };
            built.IsReadOnly = readOnlyCart;
            DataGridFitter.SetIsBillingGrid(built, readOnlyCart);
            built.Columns.Add(new DataGridTextColumn { Header = "Item", Binding = new Binding("Name"), Width = 500, MinWidth = 100 });
            built.Columns.Add(new DataGridTextColumn
            {
                Header = "Amount", Binding = new Binding("Amount") { StringFormat = "N2" }, Width = 120,
                ElementStyle = new Style(typeof(TextBlock))
                {
                    Setters = { new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right) },
                },
            });
            built.Columns.Add(new DataGridTextColumn { Header = "Code", Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            return built;
        }, width, 400);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // the Sale / Purchase item lists are read-only but marked as billing grids
    public void BillingGrid_ShrinksOnlyWhenItOverflows_AndNeverMovesOnNewRows(bool readOnlyCart)
    {
        var lines = new ObservableCollection<Line> { new() { Name = LongName + " " + LongName, Amount = LargeAmount } };
        using var host = Billing(lines, 900, out var grid, readOnlyCart);
        List<double> wide = null!;
        host.Do(() =>
        {
            wide = Widths(grid());
            Assert.Equal(new double[] { 500, 120 }, wide.Take(2));
            Assert.Equal(28, grid().RowHeight);
        });

        host.Do(() => lines.Add(new Line { Name = LongName, Amount = LargeAmount * 1000 }));
        host.Do(() => Assert.Equal(wide, Widths(grid())));

        host.Resize(500);
        host.Do(() =>
        {
            AssertNoHorizontalScroll(grid());
            Assert.Equal(120, grid().Columns[1].ActualWidth);
            var cut = Descendants<TextBlock>(Descendants<DataGridCell>(grid()).First()).First();
            var whole = Descendants<TextBlock>(Descendants<DataGridCell>(grid()).ElementAt(1)).First();
            DataGridLook.UpdateCutTextToolTip(cut);
            DataGridLook.UpdateCutTextToolTip(whole);
            Assert.Equal(TextTrimming.CharacterEllipsis, cut.TextTrimming);
            Assert.Equal(cut.Text, cut.ToolTip);
            Assert.Null(whole.ToolTip);
        });

        host.Resize(900);
        host.Do(() => Assert.Equal(wide, Widths(grid())));
    }
}
