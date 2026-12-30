using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using POS.Client.Models;
using POS.Client.Tests.Cash;
using POS.Client.ViewModels.Sessions;
using POS.Client.Views.Cash;
using POS.Client.Views.Common;
using Xunit;
using static POS.Client.Tests.Cash.CashSessionTestData;

namespace POS.Client.Tests.Views;

/// <summary>The Cash Tally screen and the session window with long names, at the sizes the shop uses.</summary>
public class CashTallyLayoutTests
{
    [Theory]
    [InlineData(1280, true)]
    [InlineData(1280, false)]
    public void Screen_fits_and_spaces_its_totals(int width, bool headOffice)
    {
        var open = Session("open", openedAt: DateTime.Now.AddDays(-2));
        var closed = Session("closed", open: false);
        closed.CashIn = 12543000.50m;
        closed.CashOut = 9500m;
        closed.Difference = -1250.50m;
        var service = new FakeCashSessionService
        {
            OnActive = _ => open, OnList = () => new List<CashSession> { open, closed }, OnPreview = _ => Preview(open),
        };

        using var host = new FittedViewHost(
            () => new CashSessionView(Cash.CashSessionTestData.Screen(service, headOffice ? null : "st1")), width, 640);

        host.Do(() =>
        {
            var grid = Assert.Single(DataGridFitterTests.VisibleGrids(host));
            DataGridFitterTests.AssertNoHorizontalScroll(grid);
            DataGridFitterTests.AssertFiguresWhole(grid);
            AssertNothingCut(host.Frame);
            AssertInside(host.Frame, DataGridFitterTests.Descendants<SessionFigureStrip>(host.Frame).Single());

            var pager = DataGridFitterTests.Descendants<OpsPagerBar>(host.Frame).Single();
            var texts = DataGridFitterTests.Descendants<TextBlock>(pager)
                .Select(t => new TextRange(t.ContentStart, t.ContentEnd).Text.Trim()).ToList();
            Assert.Contains("Total: 2 sessions", texts);
            Assert.Contains("Page 1 of 1", texts);
        });
    }

    [Theory]
    [InlineData(1184, true)]
    [InlineData(1184, false)]
    [InlineData(1008, true)]
    [InlineData(1008, false)]
    public void Session_window_fits_on_every_tab(int width, bool open)
    {
        var session = Session(open: open);
        var service = new FakeCashSessionService { OnFlow = _ => Flow(session) };
        SessionDetailViewModel vm = null!;
        using var host = new FittedViewHost(() =>
        {
            vm = Detail(service);
            _ = vm.LoadAsync();
            return new SessionDetailPanel { DataContext = vm };
        }, width, 640);

        host.Do(() =>
        {
            var grid = Assert.Single(DataGridFitterTests.VisibleGrids(host));
            Assert.Equal(27, grid.Items.Count);
            DataGridFitterTests.AssertNoHorizontalScroll(grid);
            DataGridFitterTests.AssertFiguresWhole(grid);
            Assert.True(grid.ActualHeight >= 200, $"table is only {grid.ActualHeight:0} high");
            AssertNothingCut(host.Frame);
            AssertInside(host.Frame, DataGridFitterTests.Descendants<SessionFigureStrip>(host.Frame).Single());
        });

        foreach (var tab in new[] { SessionTab.Checks, SessionTab.Notes })
        {
            host.Do(() => vm.SelectedTab = tab);
            host.Do(() =>
            {
                AssertNothingCut(host.Frame);
                Assert.All(DataGridFitterTests.Descendants<TextBlock>(host.Frame).Where(t => t.IsVisible),
                    t => AssertInside(host.Frame, t));
            });
        }
    }

    // No text on screen is trimmed with "…".
    private static void AssertNothingCut(DependencyObject root) =>
        Assert.All(DataGridFitterTests.Descendants<TextBlock>(root)
                .Where(t => t.IsVisible && t.TextTrimming != TextTrimming.None),
            t => Assert.True(
                POS.Client.Helpers.DataGridColumnMeasurer.TextWidth(t, t.Text) <= t.ActualWidth + 1, $"'{t.Text}' is cut"));

    private static void AssertInside(FrameworkElement frame, FrameworkElement element)
    {
        var box = element.TransformToAncestor(frame).TransformBounds(new Rect(element.RenderSize));
        Assert.True(box.Left >= -1 && box.Right <= frame.ActualWidth + 1,
            $"{element.GetType().Name} reaches {box.Right:0} of {frame.ActualWidth:0}");
    }
}
