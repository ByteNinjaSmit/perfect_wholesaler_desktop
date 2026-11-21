using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace POS.Client.Helpers;

/// <summary>
/// Shows a short, self-dismissing red hint under an input (e.g. "Product not found")
/// and selects the text so the user can retype straight away.
/// </summary>
public static class InlineHint
{
    private const int DisplaySeconds = 3;

    public static void Show(TextBox target, string message)
    {
        target.Focus();
        target.SelectAll();

        var tip = new ToolTip
        {
            Content = message,
            Placement = PlacementMode.Bottom,
            PlacementTarget = target,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28)),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            IsOpen = true
        };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(DisplaySeconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            tip.IsOpen = false;
        };
        timer.Start();
    }
}
