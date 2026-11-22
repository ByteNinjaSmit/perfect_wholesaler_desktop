using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace POS.Client.Helpers;

/// <summary>
/// Background helper for automated test environments.
/// Listens for screenshot requests and uses WPF RenderTargetBitmap to capture
/// pixel-perfect vector visuals directly from the UI thread without depending on
/// physical display drivers or Win32 GDI PrintWindow (which fails for WPF DirectX surfaces).
/// </summary>
public static class AutomationCaptureHelper
{
    private static CancellationTokenSource? _cts;
    private static string? _watchDir;

    public static void Start()
    {
        try
        {
            var envDir = Environment.GetEnvironmentVariable("ERP_AUTOMATION_DIR");
            _watchDir = !string.IsNullOrWhiteSpace(envDir)
                ? envDir
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PerfectWholesaler", "automation_capture");

            Directory.CreateDirectory(_watchDir);
            _cts = new CancellationTokenSource();
            Task.Run(() => PollRequestsAsync(_watchDir, _cts.Token));
        }
        catch
        {
            // Non-critical; never crash app
        }
    }

    public static void Stop()
    {
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }
        catch {}
    }

    private static async Task PollRequestsAsync(string dir, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    var reqFiles = Directory.GetFiles(dir, "*.req");
                    foreach (var req in reqFiles)
                    {
                        ProcessRequest(req);
                    }
                }
            }
            catch
            {
                // Ignore transient I/O exceptions
            }

            try
            {
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static void ProcessRequest(string reqPath)
    {
        try
        {
            var lines = File.ReadAllLines(reqPath);
            if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
            {
                File.Delete(reqPath);
                return;
            }

            var parts = lines[0].Split('|');
            var outputPath = parts[0].Trim();
            string? targetName = null;
            if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]))
            {
                targetName = parts[1].Trim();
            }

            var app = Application.Current;
            if (app == null) return;

            app.Dispatcher.Invoke(() =>
            {
                CaptureWindow(outputPath, targetName);
            });

            var donePath = Path.ChangeExtension(reqPath, ".done");
            File.WriteAllText(donePath, "OK");
            File.Delete(reqPath);
        }
        catch (Exception ex)
        {
            try
            {
                var errPath = Path.ChangeExtension(reqPath, ".err");
                File.WriteAllText(errPath, ex.ToString());
                File.Delete(reqPath);
            }
            catch {}
        }
    }

    private static void CaptureWindow(string outputPath, string? targetName)
    {
        Window? target = null;
        var windows = Application.Current.Windows.OfType<Window>().ToList();

        if (!string.IsNullOrWhiteSpace(targetName))
        {
            target = windows.FirstOrDefault(w =>
                (w.Title != null && w.Title.Contains(targetName, StringComparison.OrdinalIgnoreCase)) ||
                w.GetType().Name.Equals(targetName, StringComparison.OrdinalIgnoreCase) ||
                w.GetType().Name.Contains(targetName, StringComparison.OrdinalIgnoreCase));
        }

        target ??= windows.FirstOrDefault(w => w.IsActive)
                ?? Application.Current.MainWindow
                ?? windows.LastOrDefault();

        if (target == null) return;

        target.UpdateLayout();

        int width = (int)Math.Max(target.ActualWidth, target.Width);
        int height = (int)Math.Max(target.ActualHeight, target.Height);
        if (width <= 0) width = 1366;
        if (height <= 0) height = 768;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new VisualBrush(target), null, new Rect(0, 0, width, height));
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));

        var outDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        using var stream = File.Create(outputPath);
        encoder.Save(stream);
    }
}
