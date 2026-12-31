using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace POS.Client.Tests.Views;

/// <summary>Saves a shown view as a picture into the PW_RENDER_DIR folder; does nothing when that is not set.</summary>
internal static class ViewPicture
{
    public static void Save(FrameworkElement element, string name)
    {
        var folder = Environment.GetEnvironmentVariable("PW_RENDER_DIR");
        if (string.IsNullOrEmpty(folder)) return;
        var whole = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.White, null, whole);
            drawing.DrawRectangle(new VisualBrush(element)
                { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, whole);
        }
        var bitmap = new RenderTargetBitmap((int)whole.Width, (int)whole.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
