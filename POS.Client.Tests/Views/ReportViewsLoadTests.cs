using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Xml.Linq;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Reports;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Loads the real App.xaml merged resources (in App.xaml's own order) and constructs the shared bill
/// report views off-screen. A StaticResource inside a merged dictionary resolves only against dictionaries
/// merged EARLIER in the same list, so a wrong order or a missing key is a fatal XamlParseException at
/// first navigation, not at build time.
/// </summary>
public class ReportViewsLoadTests
{
    private const string Assembly = "POS.Client";
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string AppXamlPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "POS.Client", "App.xaml");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("POS.Client/App.xaml not found above the test output directory.");
    }

    private static XElement AppResourceDictionary() =>
        XDocument.Load(AppXamlPath()).Root!.Element(Wpf + "Application.Resources")!.Element(Wpf + "ResourceDictionary")!;

    private static List<string> MergeOrder() =>
        AppResourceDictionary().Element(Wpf + "ResourceDictionary.MergedDictionaries")!
            .Elements(Wpf + "ResourceDictionary").Select(e => (string)e.Attribute("Source")!).ToList();

    [Fact]
    public void BillReportStyles_IsMergedAfterTheDictionariesItReferences()
    {
        var order = MergeOrder();
        int Index(string name) => order.FindIndex(s => s.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase));

        var bill = Index("BillReportStyles.xaml");
        Assert.True(bill >= 0, "BillReportStyles.xaml must be merged in App.xaml");
        Assert.True(Index("Colors.xaml") >= 0 && Index("Colors.xaml") < bill, "Colors.xaml (WhiteBrush, BorderBrush) must merge before BillReportStyles");
        Assert.True(Index("Styles.xaml") >= 0 && Index("Styles.xaml") < bill, "Styles.xaml (AppFont, SecondaryButtonStyle) must merge before BillReportStyles");
    }

    /// <summary>App.xaml's resource dictionary (merged dictionaries in file order + global converters), made loadable in a test host.</summary>
    internal static ResourceDictionary LoadAppResources()
    {
        var xml = AppResourceDictionary().ToString()
            .Replace($"clr-namespace:POS.Client.Helpers\"", $"clr-namespace:POS.Client.Helpers;assembly={Assembly}\"")
            .Replace("Source=\"/Resources/", $"Source=\"pack://application:,,,/{Assembly};component/Resources/");
        var context = new ParserContext { BaseUri = new Uri($"pack://application:,,,/{Assembly};component/App.xaml") };
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        return (ResourceDictionary)XamlReader.Load(stream, context);
    }

    [Fact]
    public void WarehouseSaleReportView_And_FranchiseReportView_ConstructAgainstTheRealAppResources()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = LoadAppResources();

            // The view-models only store their services in the constructor; bindings never run off-screen.
            var warehouse = new WarehouseSaleReportViewModel(null!, null!, null!, null!, null!, null!, null!);
            var franchise = new FranchiseReportViewModel(null!, null!, null!, null!, null!, null!, null!);

            var warehouseView = new WarehouseSaleReportView(warehouse);
            var franchiseView = new FranchiseReportView(franchise);

            Assert.Same(warehouse, warehouseView.DataContext);
            Assert.Same(franchise, franchiseView.DataContext);
            Assert.True(Application.Current.Resources.Contains("BillMoneyCellStyle"), "BillReportStyles keys must be reachable app-wide");
        });
    }
}
