using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Helpers;
using POS.Client.Services.Interfaces;
using POS.Client.Tests.Help;
using POS.Client.ViewModels;
using POS.Client.Views;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Windows are shown far off screen and given a pretend work area there, so nothing flashes on the developer's
/// desktop. <see cref="WindowScaler.Attach"/> is not called: it would hook every window of the whole test run.
/// </summary>
public class WindowScalerTests
{
    private static readonly Rect Screen = new(-6000, -6000, 800, 500);

    private sealed class FakePrintWindow : Window { }

    private sealed class TallDialog : Window { }

    static WindowScalerTests() => WindowScaler.TrackDeclaredSize(typeof(TallDialog));

    // Other view tests leave bindings queued that must not run inside this test's layout pass.
    private static void RunClean(Action action)
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(action);
    }

    private static T Show<T>(T window, out Button button) where T : Window
    {
        var panel = new DockPanel { Margin = new Thickness(10) };
        button = new Button { Content = "Save", Height = 30 };
        DockPanel.SetDock(button, Dock.Bottom);
        panel.Children.Add(button);
        panel.Children.Add(new Border());
        window.Content = panel;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = Screen.Left + 50;
        window.Top = Screen.Top + 20;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static double ScaleOf(Window window) => ((FrameworkElement)window.Content).LayoutTransform.Value.M11;

    private static void AssertInsideWindow(Window window, FrameworkElement element)
    {
        var client = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var bounds = element.TransformToAncestor(client).TransformBounds(new Rect(element.RenderSize));
        Assert.True(bounds.Bottom <= client.ActualHeight + 0.5, $"bottom {bounds.Bottom} of {client.ActualHeight}");
        Assert.True(bounds.Right <= client.ActualWidth + 0.5, $"right {bounds.Right} of {client.ActualWidth}");
    }

    [Fact]
    public void DialogTallerThanTheScreen_ShrinksToFit_AndZoomingOutAndBackRestoresTheFit() => RunClean(() =>
    {
        var window = Show(new Window { Width = 600, Height = 700, ResizeMode = ResizeMode.NoResize }, out var save);
        try
        {
            WindowScaler.Apply(window, 1.0, Screen);
            window.UpdateLayout();

            var fitted = ScaleOf(window);
            Assert.InRange(fitted, 0.6, 0.75);
            Assert.Equal(Screen.Height, window.Height, 1);
            Assert.True(window.Width < 600);
            Assert.InRange(window.Top, Screen.Top, Screen.Bottom - window.Height);
            AssertInsideWindow(window, save);

            WindowScaler.Apply(window, 0.6, Screen);
            window.UpdateLayout();
            Assert.Equal(0.6, ScaleOf(window), 3);
            AssertInsideWindow(window, save);

            WindowScaler.Apply(window, 1.0, Screen);
            window.UpdateLayout();
            Assert.Equal(fitted, ScaleOf(window), 3);
            Assert.Equal(Screen.Height, window.Height, 1);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void DialogThatFits_At100Percent_IsNotTouched() => RunClean(() =>
    {
        var window = Show(new Window { Width = 400, Height = 300, MinWidth = 300 }, out _);
        try
        {
            WindowScaler.Apply(window, 1.0, Screen);

            Assert.Same(Transform.Identity, ((FrameworkElement)window.Content).LayoutTransform);
            Assert.Equal((400, 300, 300, 0), (window.Width, window.Height, window.MinWidth, window.MinHeight));
            Assert.Equal(double.PositiveInfinity, window.MaxHeight);
            Assert.Equal((Screen.Left + 50, Screen.Top + 20), (window.Left, window.Top));
        }
        finally { window.Close(); }
    });

    [Fact]
    public void UserScale_ResizesTheDialogAroundItsCentre_And100PercentRestoresIt() => RunClean(() =>
    {
        var window = Show(new Window { Width = 400, Height = 300, MinWidth = 300, MinHeight = 200 }, out var save);
        try
        {
            var centre = window.Left + 200;
            WindowScaler.Apply(window, 0.8, Screen);
            window.UpdateLayout();

            Assert.Equal(0.8, ScaleOf(window), 3);
            Assert.True(window.Width < 400 && window.Height < 300 && window.MinWidth < 300);
            Assert.Equal(centre, window.Left + window.Width / 2, 0);
            AssertInsideWindow(window, save);

            WindowScaler.Apply(window, 1.0, Screen);
            Assert.Equal((400, 300, 300, 200), (window.Width, window.Height, window.MinWidth, window.MinHeight));
        }
        finally { window.Close(); }
    });

    [Fact]
    public void SizeToContentDialog_TooTall_ShrinksWithoutSettingItsHeight() => RunClean(() =>
    {
        var window = new Window
        {
            Width = 400, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = Screen.Left, Top = Screen.Top,
            ShowInTaskbar = false, ShowActivated = false,
            Content = new Border { Height = 650, Margin = new Thickness(8) },
        };
        window.Show();
        try
        {
            window.UpdateLayout();
            WindowScaler.Apply(window, 1.0, Screen);
            window.UpdateLayout();

            Assert.InRange(ScaleOf(window), 0.6, 0.8);
            Assert.Equal(SizeToContent.Height, window.SizeToContent);
            Assert.Equal(Screen.Height, window.ActualHeight, 0);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void DialogCutByWindowsItself_IsFittedFromItsDesignedHeight() => RunClean(() =>
    {
        // Taller than Windows allows: Height itself comes back cut, as on a small laptop.
        var designed = SystemParameters.MaximumWindowTrackHeight + 300;
        var window = Show(new TallDialog { Width = 600, Height = designed }, out var save);
        try
        {
            Assert.True(window.Height < designed);
            var chrome = window.ActualHeight - ((FrameworkElement)VisualTreeHelper.GetChild(window, 0)).ActualHeight;
            var screen = new Rect(Screen.Left, Screen.Top, 800, designed * 0.8);

            WindowScaler.Apply(window, 1.0, screen);
            window.UpdateLayout();

            var margins = chrome + 20;
            Assert.Equal((screen.Height - margins) / (designed - margins), ScaleOf(window), 3);
            AssertInsideWindow(window, save);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void PrintWindows_AreNeverTouched() => RunClean(() =>
    {
        var window = Show(new FakePrintWindow { Width = 600, Height = 700 }, out _);
        try
        {
            WindowScaler.Apply(window, 0.8, Screen);

            Assert.Same(Transform.Identity, ((FrameworkElement)window.Content).LayoutTransform);
            Assert.Equal((600, 700), (window.Width, window.Height));
        }
        finally { window.Close(); }
    });

    [Fact]
    public void EveryWindowThatPrintsItsOwnVisual_IsExcluded()
    {
        var printing = typeof(POS.Client.App).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(Window))
                        && t.GetMethod("BuildJob", BindingFlags.NonPublic | BindingFlags.Instance) != null)
            .ToList();

        Assert.NotEmpty(printing);
        Assert.All(printing, t => Assert.True(WindowScaler.IsExcluded(t), t.Name));
        Assert.All(new[]
        {
            typeof(POS.Client.Views.Common.PrintPreviewWindow), typeof(POS.Client.Views.Labels.LabelDesignerWindow),
            typeof(POS.Client.Views.Products.BulkBarcodeWindow), typeof(POS.Client.Views.Products.BarcodePrintWindow),
            typeof(POS.Client.Views.Staff.SalarySlipPrintWindow),
        }, t => Assert.True(WindowScaler.IsExcluded(t), t.Name));
        Assert.False(WindowScaler.IsExcluded(typeof(MainWindow)));
        Assert.False(WindowScaler.IsExcluded(typeof(POS.Client.Views.Auth.LoginWindow)));
    }

    [Fact]
    public void ATransformTheWindowAlreadyHad_IsLeftAlone() => RunClean(() =>
    {
        var window = Show(new Window { Width = 600, Height = 700 }, out _);
        var own = new ScaleTransform(2, 2);
        ((FrameworkElement)window.Content).LayoutTransform = own;
        try
        {
            WindowScaler.Apply(window, 0.8, Screen);

            Assert.Same(own, ((FrameworkElement)window.Content).LayoutTransform);
            Assert.Equal(700, window.Height);
        }
        finally { window.Close(); }
    });

    // ── Main window ─────────────────────────────────────────────────────────

    private sealed class NoNavigation : INavigationService
    {
        public string CurrentView => string.Empty;
        public void NavigateTo(string viewName) { }
        public void GoBack() { }
        public event EventHandler<string> NavigationChanged { add { } remove { } }
    }

    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    // The view model's constructor is skipped: every menu item then keeps its default (visible) state.
    private static MainWindow CreateMainWindow()
    {
        Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
        var viewModel = (MainViewModel)RuntimeHelpers.GetUninitializedObject(typeof(MainViewModel));
        return new MainWindow(viewModel, new NoNavigation(), new FakePermissions(true), new NoServices());
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    [Theory]
    [InlineData(1920, false)]
    [InlineData(1366, false)]
    [InlineData(1024, true)]
    [InlineData(683, true)]   // a 1024 px screen at 150%
    public void MenuBar_NeverCutsOffLogout(double width, bool wraps)
    {
        RunClean(() =>
        {
            var root = (Grid)CreateMainWindow().Content;
            root.Measure(new Size(width, 700));
            root.Arrange(new Rect(0, 0, width, 700));
            root.UpdateLayout();

            var logout = Descendants<Button>(root).Single(b => b.Content as string == "Logout");
            var logoutBounds = logout.TransformToAncestor(root).TransformBounds(new Rect(logout.RenderSize));
            Assert.True(logoutBounds.Width > 40 && logoutBounds.Left >= 0 && logoutBounds.Right <= width + 0.5,
                $"Logout: {logoutBounds}");

            var menu = Descendants<WrapPanel>(root).First();
            Assert.Equal(wraps, menu.ActualHeight > 40);
            if (!wraps) Assert.Equal(30, root.RowDefinitions[0].ActualHeight, 0);
            foreach (FrameworkElement item in menu.Children)
            {
                var bounds = item.TransformToAncestor(root).TransformBounds(new Rect(item.RenderSize));
                Assert.True(bounds.Right <= width + 0.5 || menu.ActualWidth < item.ActualWidth, $"{item}: {bounds}");
            }
        });
    }

    [Fact]
    public void MainWindow_BiggerThanTheScreen_IsCappedToIt_AndOnlyReflows()
    {
        RunClean(() =>
        {
            var screen = new Rect(-6000, -6000, 1000, 560);
            var window = CreateMainWindow();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = screen.Left;
            window.Top = screen.Top;
            window.ShowInTaskbar = false;
            window.ShowActivated = false;
            window.Show();
            try
            {
                window.UpdateLayout();
                WindowScaler.Apply(window, 0.8, screen);

                Assert.Equal((1000, 560, 1000, 560),
                    (window.Width, window.Height, window.MinWidth, window.MinHeight));
                Assert.Equal((screen.Left, screen.Top), (window.Left, window.Top));
                // Narrower than the design width: zoomed out to fit, which is already past the user's 80%.
                Assert.Equal(ClientWidth(window) / 1280, ScaleOf(window), 3);
            }
            finally { window.Close(); }
        });
    }

    private static double ClientWidth(Window window) =>
        ((FrameworkElement)VisualTreeHelper.GetChild(window, 0)).ActualWidth;

    [Theory]
    [InlineData(1920, 1.0, 1.0)]
    [InlineData(1366, 1.0, 1.0)]
    [InlineData(1350, 1.0, 1.0)]   // the client area of a 1366 window
    [InlineData(1280, 1.0, 1.0)]
    [InlineData(1093, 1.0, 1093.0 / 1280)]   // 1366 px at 125%
    [InlineData(1024, 1.0, 0.8)]
    [InlineData(1024, 0.9, 0.8)]   // the user's zoom-out is not added to the fit
    [InlineData(1024, 0.6, 0.6)]
    [InlineData(1024, 1.2, 0.96)]
    [InlineData(1920, 1.2, 1.2)]
    [InlineData(400, 1.0, 0.5)]
    [InlineData(0, 0.8, 0.8)]
    public void MainWindowScale_GivesEveryScreenTheDesignWidth(double clientWidth, double user, double expected) =>
        Assert.Equal(expected, UiScaleMath.MainWindowScale(user, clientWidth), 3);

    [Theory]
    [InlineData(1093)]
    [InlineData(1024)]
    public void MainWindow_OnANarrowScreen_IsZoomedToTheDesignWidth_AndFollowsItsSize(double width)
    {
        Window window = null!;
        RunClean(() =>
        {
            window = CreateMainWindow();
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = window.Top = -8000;
            window.ShowInTaskbar = false;
            window.ShowActivated = false;
            window.Show();
            window.UpdateLayout();
            WindowScaler.Apply(window, 1.0, new Rect(-8000, -8000, width, 700));
        });
        try
        {
            WpfStaHost.Drain();
            RunClean(() =>
            {
                window.UpdateLayout();
                var root = (FrameworkElement)window.Content;
                Assert.Equal(ClientWidth(window) / 1280, ScaleOf(window), 3);
                Assert.Equal(1280, root.ActualWidth, 0);
                window.MinWidth = 0;
                window.Width = 1400;
            });
            WpfStaHost.Drain();
            // Windows keeps a window no wider than the screen, so a small build machine does not reach 1400.
            RunClean(() => Assert.Equal(Math.Min(1.0, ClientWidth(window) / 1280), ScaleOf(window), 3));
        }
        finally { WpfStaHost.Run(() => window.Close()); }
    }
}
