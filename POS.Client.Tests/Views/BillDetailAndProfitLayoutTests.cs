using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Models.BillDetail;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common.BillDetail;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The bill viewer at its narrowest and the Profit Report on a small screen, laid out off screen.</summary>
public class BillDetailAndProfitLayoutTests
{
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
    public void BillViewer_AtItsMinimumWidth_FitsEveryColumnWithoutScrollingSideways()
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var line = new BillDetailLine
            {
                No = 99, Name = "Women Printed Cotton Anarkali Kurta Set With Dupatta - Extra Large Festive Collection",
                Note = "Barcode 8901234567890", Qty = 999, FreeQty = 99, Unit = "pcs", Mrp = 99999.99m, Rate = 99999.99m,
                DiscountPercent = 12.5m, GstPercent = 12, Taxable = 999999.99m, Gst = 99999.99m, Total = 999999.99m,
            };
            var window = new BillDetailWindow(new BillDetailDocument { Lines = Enumerable.Repeat(line, 12).ToList() })
            {
                Width = 760, Height = 480, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -6000, Top = -6000, ShowActivated = false, ShowInTaskbar = false,
            };
            try
            {
                window.Show();
                window.UpdateLayout();

                var grid = Descendants<DataGrid>(window).First();
                var scroll = Descendants<ScrollViewer>(grid).First();
                Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 0.5, $"columns {scroll.ExtentWidth} > {scroll.ViewportWidth}");
                Assert.All(grid.Columns, c => Assert.Equal(Visibility.Visible, c.Visibility));

                // Columns that are empty on every line give their room to the item name.
                window.DataContext = new BillDetailDocument { Lines = new[] { new BillDetailLine { No = 1, Name = "Kurta", Qty = 1, Rate = 10, Total = 10 } } };
                window.UpdateLayout();
                Assert.Equal(new[] { "#", "Item", "Qty", "Rate", "Total" },
                    grid.Columns.Where(c => c.Visibility == Visibility.Visible).Select(c => (string)c.Header));
            }
            finally { window.Close(); }
        });
    }

    private sealed class ManyStores : IProfitReportService
    {
        public Task<ProfitSummary> GetSummaryAsync(ReportQuery query) => Task.FromResult(new ProfitSummary
        {
            Stores = Enumerable.Range(1, 14).Select(i => new StoreProfit
            {
                Name = $"A franchise store with a very long name number {i}", Revenue = 99999999m, Cost = 1m, Profit = 99999998m, MarginPct = 100,
            }).ToList(),
        });

        public Task<List<ProfitProductRow>> GetByProductAsync(ReportQuery query) => Task.FromResult(new List<ProfitProductRow>
        {
            new() { Name = new string('W', 120), QtySold = 999999, Revenue = 99999999m, Cost = 99999999m, Profit = -99999999m, MarginPct = -100 },
        });
    }

    [Fact]
    public void ProfitReport_With14Stores_KeepsHalfForTheProductsAndFits1280()
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var vm = new ProfitReportViewModel(new ManyStores(), new FakeFinancialYears(), null!, new FakeAuth(null),
                new FakePermissions(isSuperAdmin: true), new NoopExporter());
            var view = new ProfitReportView(vm);
            vm.RefreshCommand.Execute(null);
            for (var pass = 0; pass < 2; pass++)
            {
                view.Measure(new Size(1280, 640));
                view.Arrange(new Rect(0, 0, 1280, 640));
                view.UpdateLayout();
            }

            var cards = (ScrollViewer)view.FindName("LocationScroll");
            var grid = (DataGrid)view.FindName("ProductsGrid");
            Assert.True(cards.ExtentHeight > cards.ViewportHeight, "the store cards should scroll");
            Assert.True(grid.ActualHeight >= cards.ActualHeight - 1, $"table {grid.ActualHeight} < cards {cards.ActualHeight}");
            Assert.True(grid.ActualWidth <= 1280);
            Assert.True(grid.Columns.Sum(c => c.ActualWidth) <= grid.ActualWidth + 1,
                $"columns {grid.Columns.Sum(c => c.ActualWidth)} > grid {grid.ActualWidth}");
        });
    }
}
