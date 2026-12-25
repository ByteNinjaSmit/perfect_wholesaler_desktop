using System.Windows;
using POS.Client.ViewModels.StockReduction;
using POS.Client.Views.StockReduction;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>Constructs both stock reduction windows against the real App resources.</summary>
public class StockReductionViewsLoadTests
{
    [Fact]
    public void StockReductionWindows_ConstructAgainstTheRealAppResources()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();

            _ = new StockReductionWindow(new StockReductionEntryViewModel(null!, null!, null!, null!), null!, null);
            _ = new StockReductionEntriesWindow(new StockReductionListViewModel(null!, null!, null!, null!, null!, null!));
        });
    }
}
