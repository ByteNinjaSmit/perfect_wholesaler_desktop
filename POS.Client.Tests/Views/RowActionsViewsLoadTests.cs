using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;
using POS.Client.Views.FranchiseSales;
using POS.Client.Views.Reports;
using POS.Client.Views.Reports.Controls;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Constructs every view touched by the row-actions / payment-history work against the real App resources, so a
/// bad StaticResource or XAML typo is a test failure here instead of a fatal XamlParseException at first navigation.
/// </summary>
public class RowActionsViewsLoadTests
{
    [Fact]
    public void ReportRowActions_ShowsEachButtonOnlyWhenCommandPermissionAndRowAllow()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var actions = new ReportRowActions
            {
                ViewCommand = new NoopCommand(),
                ReceiveCommand = new NoopCommand(),
                PrintCommand = new NoopCommand(),
                PrintText = "Sale Bill",
            };
            var host = (StackPanel)actions.Content;
            Button Button(int i) => (Button)host.Children[i];

            Assert.Equal(Visibility.Visible, Button(0).Visibility);      // view
            Assert.Equal(Visibility.Visible, Button(1).Visibility);      // receive
            Assert.Equal(Visibility.Visible, Button(2).Visibility);      // print
            Assert.Equal("Sale Bill", Button(2).Content);
            Assert.Equal(Visibility.Collapsed, Button(3).Visibility);    // no second print command

            actions.ReceiveEligible = false;                              // row has no due
            Assert.Equal(Visibility.Collapsed, Button(1).Visibility);
            actions.ReceiveEligible = true;
            actions.CanReceive = false;                                   // no permission
            Assert.Equal(Visibility.Collapsed, Button(1).Visibility);
            actions.CanPrint = false;
            Assert.Equal(Visibility.Collapsed, Button(2).Visibility);
        });
    }

    [Fact]
    public void ReportViewsWithRowActions_AndPaymentViews_ConstructAgainstTheRealAppResources()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();

            _ = new CreditReportView(new CreditReportViewModel(null!, null!, null!, null!, null!, null!, null!, null!, null!), null!);
            _ = new SaleReturnReportView(new SaleReturnReportViewModel(null!, null!, null!, null!, null!, null!, null!, null!));
            _ = new AccountGroupsPanel();
            _ = new PaymentHistoryPanel { DataContext = PaymentHistorySummary.Build(100m, 40m, "partial", null) };

            var detail = new SaleDetail { Summary = new SaleSummaryNested { GrandTotal = 100m }, PaidAmount = 40m, PaymentStatus = "partial" };
            _ = new FranchiseSaleViewWindow(detail, "Warehouse", "Branch A");
            _ = new PurchaseViewWindow(new PurchaseInvoice { GrandTotal = 100m, PaidAmount = 40m, PaymentStatus = "partial" });

            var branch = new FranchiseBranchAccount { StoreId = "s1", StoreName = "Alpha", Outstanding = 10m };
            _ = new BranchReceiveWindow(new BranchReceiveViewModel(null!, null!, branch, null));
        });
    }

    private sealed class NoopCommand : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) { }
    }
}
