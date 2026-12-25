using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using POS.Client.Models;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels;
using POS.Client.ViewModels.OpeningStock;
using POS.Client.Views.Inventory;
using POS.Client.Views.OpeningStock;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>Loads the opening stock window and the history sidebar against the real App resources.</summary>
public class StockViewsLoadTests
{
    [Fact]
    public void OpeningStockWindow_MarksEveryRequiredColumn()
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var vm = new OpeningStockEntryViewModel(null!, null!, null!, null!);
            vm.Lines.Add(new OpeningStockLine(new Product { Name = "SHIRT", Barcode = "34998", Unit = "PCS", PurchaseRate = 500, RetailRate = 350 }, true));
            var window = new OpeningStockWindow(vm, null!, null);
            var grid = (DataGrid)window.FindName("LinesGrid");

            Assert.Equal(new[] { "Qty *", "Cost Rate *", "MRP *", "Retail *", "Wholesale *" },
                grid.Columns.Select(c => c.Header as string).Where(h => h?.EndsWith('*') == true));
            RenderIfAsked((FrameworkElement)window.Content, vm, 1060, 640, "opening");
        });
    }

    [Fact]
    public void HistoryPanel_ShowsOnlyWhileOpen()
    {
        WpfStaHost.Drain();   // leftover binding work of earlier views must not swallow this one's
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var vm = new ProductHistoryViewModel(null!) { Title = "SHIRT", Subtitle = "34998  ·  Warehouse  ·  In stock: 37 PCS" };
            vm.Entries.Add(new ProductHistoryEntry
            {
                Kind = "stock", Action = "stock_reduction", QtyChange = -3, BeforeQty = 40, AfterQty = 37, RefNo = "2", By = "Asha",
                Note = "Damaged in rain", At = new DateTime(2026, 12, 25, 6, 0, 0, DateTimeKind.Utc),
            });
            vm.Entries.Add(new ProductHistoryEntry
            {
                Kind = "price", Action = "PRICE_CHANGED", By = "Asha", At = new DateTime(2026, 12, 24, 6, 0, 0, DateTimeKind.Utc),
                Changes = { new ProductPriceChange { Field = "retailRate", Before = 600, After = 650 }, new ProductPriceChange { Field = "mrp", After = 700 } },
            });
            vm.Entries.Add(new ProductHistoryEntry
            {
                Kind = "stock", Action = "opening_stock", QtyChange = 40, AfterQty = 40, RefNo = "7", By = "Asha", At = new DateTime(2026, 12, 23, 6, 0, 0, DateTimeKind.Utc),
                Rates = new ProductHistoryRates { PurchaseRate = 500, WholesaleRate = 600, RetailRate = 600, Mrp = 700 },
            });
            var panel = new ProductHistoryPanel { DataContext = vm };
            panel.Measure(new Size(900, 600));   // attaches the bindings of a view that is in no window
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.Equal(Visibility.Collapsed, panel.Visibility);

            vm.IsOpen = true;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.Equal(Visibility.Visible, panel.Visibility);
            RenderIfAsked(panel, vm, 900, 600, "history");
        });
    }

    public class FakePermissions : System.Reflection.DispatchProxy
    {
        public bool SuperAdmin { get; set; }
        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args) =>
            method!.Name == "get_" + nameof(IPermissionService.IsSuperAdmin) ? SuperAdmin
            : method.ReturnType == typeof(bool) ? true : null;
    }

    [Theory]
    [InlineData(true, Visibility.Visible)]
    [InlineData(false, Visibility.Collapsed)]
    public void HistoryEye_IsForTheSuperAdminOnly(bool superAdmin, Visibility expected)
    {
        WpfStaHost.Run(() =>
        {
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            var permissions = System.Reflection.DispatchProxy.Create<IPermissionService, FakePermissions>();
            ((FakePermissions)(object)permissions).SuperAdmin = superAdmin;
            var vm = new InventoryViewModel(null!, null!, null!, permissions, null!, null!, null!);
            var view = new InventoryView(vm, permissions);

            Assert.Equal(expected, ((DataGridColumn)view.FindName("ColHistory")).Visibility);

            if (superAdmin) return;
            vm.ViewHistoryCommand.Execute(new InventoryItem { Product = new InventoryProduct { Id = "p1" } });
            Assert.False(vm.History.IsOpen);
        });
    }

    /// <summary>Set PW_RENDER_DIR to look at the result by eye.</summary>
    private static void RenderIfAsked(FrameworkElement content, object dataContext, int width, int height, string name, Action? afterShown = null)
    {
        var dir = Environment.GetEnvironmentVariable("PW_RENDER_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var dpi = VisualTreeHelper.GetDpi(content).DpiScaleX;
        // A real (off-screen, never activated) window handle: grids and lists only lay out fully inside one.
        using var host = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters(name, (int)(width * dpi), (int)(height * dpi))
        {
            PositionX = -20000, PositionY = -20000, WindowStyle = unchecked((int)0x90000000), ExtendedWindowStyle = 0x08000080,
        });
        if (content.Parent is Window owner) owner.Content = null;
        content.DataContext = dataContext;
        host.RootVisual = content;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        afterShown?.Invoke();
        for (var pass = 0; pass < 3; pass++) Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        content.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(dir, name + ".png"));
        encoder.Save(file);
        host.RootVisual = null;
    }
}
