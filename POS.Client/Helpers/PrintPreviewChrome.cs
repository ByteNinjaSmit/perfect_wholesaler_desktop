using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace POS.Client.Helpers;

/// <summary>Shared look-and-feel tweaks of the bill preview windows (report mode footer, paged A4 preview).</summary>
public static class PrintPreviewChrome
{
    public const string SaveToPdfText = "Save to PDF";
    public const string PrintText = "Print";
    private const double ActionWidth = 100;
    private static readonly Brush PreviewBackground = new SolidColorBrush(Color.FromRgb(0x75, 0x75, 0x75));

    /// <summary>
    /// Report previews show exactly two footer actions, in this order: Save to PDF, Print.
    /// Close is removed (Esc / the window X still close the window); billing-screen previews never call this.
    /// </summary>
    public static void ApplyReportFooter(Button print, Button savePdf, Button close)
    {
        close.Visibility = Visibility.Collapsed;
        savePdf.Content = SaveToPdfText;
        savePdf.Width = ActionWidth;
        print.Content = PrintText;
        print.Width = ActionWidth;
        print.Margin = new Thickness(0);
        if (print.Parent is Panel panel && panel.Children.IndexOf(savePdf) > panel.Children.IndexOf(print))
        {
            panel.Children.Remove(savePdf);
            panel.Children.Insert(panel.Children.IndexOf(print), savePdf);
        }
    }

    /// <summary>
    /// When the bill runs past one A4 sheet, covers the live (continuous) document with the same pages the printer
    /// and the PDF get, so the preview shows exactly the printed pagination. No-op for a one-sheet bill.
    /// </summary>
    /// <returns>Number of sheets.</returns>
    public static int ShowPagedPreview(Panel host, FrameworkElement root, PrintJob job)
    {
        root.UpdateLayout();
        var paginator = A4BillPaginator.Create(root);
        if (paginator.PageCount <= 1) return paginator.PageCount;

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var page in PrintOutput.RenderPreviewPages(job))
        {
            stack.Children.Add(new Border
            {
                Background = Brushes.White,
                Margin = new Thickness(0, 0, 0, 12),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 4, Opacity = 0.35 },
                Child = new Image { Source = page, Stretch = Stretch.None },
            });
        }
        // The taller overlay must not stretch the live document: Print / Save to PDF paginate that same element,
        // and a stretched bill would come out with extra, half-empty sheets.
        foreach (var child in host.Children.OfType<FrameworkElement>()) child.VerticalAlignment = VerticalAlignment.Top;
        var overlay = new Border { Background = PreviewBackground, VerticalAlignment = VerticalAlignment.Stretch, Child = stack };
        Panel.SetZIndex(overlay, 10);
        host.Children.Add(overlay);
        return paginator.PageCount;
    }
}
