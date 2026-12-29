using System.Windows;
using System.Windows.Controls;
using POS.Client.Tests.Reports;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>The Credit Statement screen and its View window, built against the real App resources and laid out off screen.</summary>
public class CreditStatementViewLoadTests
{
    [Fact]
    public void Screen_Constructs_AndItsColumnsFit1280Wide()
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var row = CreditData.Row("customer", key: "c~m~9");
            var service = new FakeCreditStatement { OnGet = _ => Task.FromResult(CreditData.Result(row)) };
            var vm = CreditData.ViewModel(service, new CreditPermissions(superAdmin: true));
            var view = new CreditStatementView(vm, null!);
            vm.RefreshCommand.Execute(null);

            view.Measure(new Size(1280, 660));
            view.Arrange(new Rect(0, 0, 1280, 660));
            view.UpdateLayout();

            var grid = (DataGrid)view.FindName("AccountsGrid");
            Assert.Single(grid.Items);
            Assert.True(grid.Columns.Sum(c => c.ActualWidth) <= grid.ActualWidth + 1,
                $"columns {grid.Columns.Sum(c => c.ActualWidth)} > grid {grid.ActualWidth}");
            _ = new CreditAccountDetailWindow(vm.Detail);

            // Filters open, History and Stats build against the same resources.
            vm.ToggleMoreFiltersCommand.Execute(null);
            foreach (var tab in new[] { vm.Tabs.Single(t => t.Kind == "history"), vm.Tabs.Single(t => t.Kind == "stats") })
            {
                vm.SelectTabCommand.Execute(tab);
                view.Measure(new Size(1280, 660));
                view.Arrange(new Rect(0, 0, 1280, 660));
                view.UpdateLayout();
            }
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)view.FindName("Footer")).Visibility);
        });
    }
}
