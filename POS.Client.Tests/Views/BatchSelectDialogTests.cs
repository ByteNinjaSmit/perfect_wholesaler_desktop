using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;
using POS.Client.Views.Sales;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The batch picker of the billing screens: customers can see it, so it never shows the cost.</summary>
[Collection(DialogHook.Collection)]
public class BatchSelectDialogTests
{
    private const double NarrowestRateColumn = 80;

    [Theory]
    [InlineData(false)]   // Sale Invoice
    [InlineData(true)]    // Franchise Sale
    public void ShowsSellingRates_ButNoPurchaseRate(bool showWholesaleRate)
    {
        var batches = new List<InventoryBatch> { Batch("b1", 25, 6198), Batch("b2", 27, 1) };

        TransferReturnViewsTests.Show(
            () => new BatchSelectDialog("SHIRT", batches, isWholesale: false, showWholesaleRate),
            window =>
            {
                var grid = (DataGrid)window.FindName("BatchGrid");
                var columns = grid.Columns.Where(c => c.Visibility == Visibility.Visible)
                    .ToDictionary(c => (string)c.Header, c => c.ActualWidth);

                Assert.DoesNotContain("Purchase Rate", columns.Keys);
                Assert.Equal(showWholesaleRate, columns.ContainsKey("Wholesale Rate"));
                Assert.DoesNotContain(DataGridFitterTests.Descendants<TextBlock>(window), t => t.Text?.Contains("301") == true);
                foreach (var rate in columns.Where(c => c.Key == "MRP" || c.Key.EndsWith("Rate")))
                    Assert.True(rate.Value >= NarrowestRateColumn, $"{rate.Key} is only {rate.Value:0} px");
                // The columns take the room the cost column left.
                Assert.InRange(columns.Values.Sum(), grid.ActualWidth - 25, grid.ActualWidth + 1);
            },
            showWholesaleRate ? "batch-franchise" : "batch-sale");
    }

    private static InventoryBatch Batch(string id, int day, decimal qty) => new()
    {
        Id = id, BatchDate = new DateTime(2026, 12, day), RemainingQty = qty,
        Mrp = 900, RetailRate = 450, WholesaleRate = 330, PurchaseRate = 301,
    };
}
