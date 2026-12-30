using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Helpers;

namespace POS.Client.Tests.Views;

/// <summary>
/// Shows content far off screen at a chosen layout size, with the app's resources and the grid fitter attached,
/// and lets the fit (which runs after layout) finish.
/// </summary>
internal sealed class FittedViewHost : IDisposable
{
    private Window _window = null!;
    private Border _frame = null!;

    public FittedViewHost(Func<FrameworkElement> build, double width, double height)
    {
        WpfStaHost.Drain();
        WpfStaHost.Run(() =>
        {
            DataGridFitter.Attach();
            Application.Current.Resources = ReportViewsLoadTests.LoadAppResources();
            _frame = new Border { Width = width, Height = height, Background = Brushes.White, Child = build() };
            _window = new Window
            {
                // A canvas, so a layout wider than this PC's screen is not clipped by the window.
                Content = new Canvas { Children = { _frame } }, Width = 400, Height = 300, WindowStyle = WindowStyle.None,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000,
                ShowInTaskbar = false, ShowActivated = false,
            };
            _window.Show();
        });
        Settle();
    }

    public FrameworkElement Content => (FrameworkElement)_frame.Child;
    public FrameworkElement Frame => _frame;

    /// <summary>Runs on the UI thread, then waits for the queued fit.</summary>
    public void Do(Action action)
    {
        WpfStaHost.Run(action);
        Settle();
    }

    public void Resize(double width) => Do(() => _frame.Width = width);

    // Layout, then the fit queued behind it, then the layout the fit caused.
    public static void Settle()
    {
        for (var i = 0; i < 4; i++) WpfStaHost.Drain();
    }

    public void Dispose()
    {
        WpfStaHost.Run(() => _window.Close());
        WpfStaHost.Drain();
    }
}
