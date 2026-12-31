using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Tests.Help;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The franchise ledger shares its grid with Party Statement: an opened bill must fit here too.</summary>
public class BranchStatementLayoutTests
{
    private static FranchiseLedger Ledger() => new()
    {
        Party = new FranchiseLedgerParty { StoreId = "s1", Name = "Alpha", Group = "Sundry Debtors", Mobile = "9000000000" },
        OpeningBalance = 752538m,
        Vouchers =
        {
            new LedgerVoucher
            {
                Date = "2026-12-05", VchType = "Sales", Particulars = "(As Per Details)", VchNo = "F101", Debit = 1679605m,
                Balance = 2432143m,
                Breakup = new()
                {
                    new() { Label = "Discount On Sale", Amount = 15360m, Side = "Dr" },
                    new() { Label = "Sales", Amount = 1694965m, Side = "Cr" },
                },
                Items = new()
                {
                    new() { Name = "Cotton shirt, full sleeve, checks (assorted sizes)", Qty = 1200, FreeQty = 2, Unit = "Pcs", Rate = 450m, DiscountPercent = 12.5m, TaxPercent = 5m, TaxAmount = 25650m, Value = 538650m },
                    new() { Name = "Denim jeans", Qty = 600, Unit = "Pcs", Rate = 1150m, TaxPercent = 12m, TaxAmount = 82800m, Value = 772800m, Description = "Winter lot" },
                },
            },
            new LedgerVoucher
            {
                Date = "2026-12-19", VchType = "Receipt", Particulars = "DEMO COOPERATIVE BANK CURRENT ACCOUNT", VchNo = "TXN-0042",
                Credit = 752538m, Balance = 1679605m,
            },
        },
        Totals = new LedgerTotals { Debit = 1679605m, Credit = 752538m },
        ClosingBalance = 1679605m,
    };

    [Theory]
    [InlineData(900, 480)]
    [InlineData(1180, 680)]
    public void An_open_bill_fits_without_sideways_scrolling(int width, int height)
    {
        var service = new FakeStatementFranchiseService
        {
            Result = new FranchiseBranchStatement { Period = new FranchiseBranchStatementPeriod { From = "2026-04-01", To = "2027-03-31" } },
            Ledger = Ledger(),
        };
        var vm = new BranchStatementViewModel(service, new NoopExporter(),
            new FakePermissions(true, AppModules.FranchiseSales, AppModules.Sales), new FakeAuth(new UserInfo { Username = "u" }),
            new FranchiseBranchAccount { StoreId = "s1", StoreName = "Alpha" }, "fy1");
        using var host = new FittedViewHost(() =>
        {
            var window = new BranchStatementWindow(vm);
            var content = (FrameworkElement)window.Content;
            window.Content = null;
            content.DataContext = vm;
            // The window's own resources go with its content.
            content.Resources.MergedDictionaries.Add(window.Resources);
            _ = vm.LoadAsync();
            return content;
        }, width, height);

        host.Do(() => DataGridFitterTests.VisibleGrids(host).First(g => g.Name == "Lines").SelectedIndex = 0);
        host.Do(() =>
        {
            ViewPicture.Save(host.Frame, $"franchise-{width}");
            var grids = DataGridFitterTests.VisibleGrids(host);
            Assert.Equal(2, grids.Count); // the ledger and the items of the open bill
            Assert.All(grids, DataGridFitterTests.AssertNoHorizontalScroll);
            Assert.All(grids, DataGridFitterTests.AssertFiguresWhole);
        });
    }
}
