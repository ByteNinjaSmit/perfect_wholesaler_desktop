using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Services.Export;
using POS.Client.Tests.Views;
using POS.Client.Views.Common;
using Xunit;

namespace POS.Client.Tests.Printing;

public sealed class PrintLogoTests : IDisposable
{
    private const string LogoUrl = "https://example.test/logo.png";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pw-logo-" + Guid.NewGuid().ToString("N"));
    private string CachePath => Path.Combine(_folder, "print-logo.png");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static byte[] Png(int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, new byte[width * height * 4], width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    [Fact]
    public void Bundled_logo_is_used_when_nothing_is_cached() => WpfStaHost.Run(() =>
        Assert.True(new PrintLogoStore(CachePath).Current.PixelWidth > 0));

    [Fact]
    public void Downloaded_logo_is_cached_for_offline_use() => WpfStaHost.Run(() =>
    {
        var bytes = Png(30, 10);
        var online = new PrintLogoStore(CachePath, _ => Task.FromResult(bytes));
        online.RefreshAsync(LogoUrl).GetAwaiter().GetResult();
        Assert.Equal(30, online.Current.PixelWidth);

        var offline = new PrintLogoStore(CachePath, _ => Task.FromException<byte[]>(new IOException("offline")));
        offline.RefreshAsync(LogoUrl).GetAwaiter().GetResult();
        Assert.Equal(30, offline.Current.PixelWidth);
    });

    [Fact]
    public void Removing_the_business_logo_drops_the_cache() => WpfStaHost.Run(() =>
    {
        var store = new PrintLogoStore(CachePath, _ => Task.FromResult(Png(30, 10)));
        store.RefreshAsync(LogoUrl).GetAwaiter().GetResult();
        store.RefreshAsync(null).GetAwaiter().GetResult();
        Assert.False(File.Exists(CachePath));
        Assert.NotEqual(30, store.Current.PixelWidth);
    });

    [Fact]
    public void Header_puts_the_logo_left_of_the_firm_block_without_overlap()
    {
        WpfStaHost.Drain();   // bindings other view tests left queued must not run inside this layout pass
        WpfStaHost.Run(() =>
        {
            var firm = new TextBlock { Text = "Firm", TextAlignment = TextAlignment.Center };
            var header = new PrintLogoHeader { Content = firm };
            header.Measure(new Size(600, double.PositiveInfinity));
            header.Arrange(new Rect(header.DesiredSize with { Width = 600 }));
            header.UpdateLayout();

            var left = firm.TransformToAncestor(header).Transform(new Point()).X;
            Assert.True(left >= PrintLayout.LogoMaxWidth, $"firm block starts at {left}");
        });
    }

    [Fact]
    public void Report_paginator_draws_the_logo() => WpfStaHost.Run(() =>
    {
        var logo = new PrintLogoStore(CachePath).Current;
        var doc = new ExportDocument("Statement", "statement", Array.Empty<(string, string)>(), Array.Empty<ExportSheet>());
        var header = new ExportHeader("Firm", "GSTIN", "tester", new DateTime(2026, 12, 11));
        var page = new PdfTablePaginator(doc, header, logo).GetPage(0);

        var drawing = VisualTreeHelper.GetDrawing((DrawingVisual)page.Visual);
        Assert.True(ContainsImage(drawing, logo));
    });

    private static bool ContainsImage(Drawing drawing, ImageSource image) => drawing switch
    {
        ImageDrawing found => ReferenceEquals(found.ImageSource, image),
        DrawingGroup group => group.Children.Any(child => ContainsImage(child, image)),
        _ => false,
    };
}
