using System.Diagnostics;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Configuration;
using POS.Client.Services;

namespace POS.Client.Helpers;

/// <summary>Paper a print job is laid out for.</summary>
public enum PrintPaper
{
    /// <summary>80 mm roll: fixed width, height follows the content.</summary>
    Thermal80,
    /// <summary>A4 portrait sheet (all bill layouts and reports; A5 is no longer used).</summary>
    A4,
    /// <summary>Continuous label roll: custom width and height per label.</summary>
    Roll,
}

/// <summary>One document to print (a single visual, or a multi-page paginator).</summary>
public sealed class PrintJob
{
    /// <summary>Spooler job name / PDF title, e.g. "Sale Invoice - 15".</summary>
    public required string Title { get; init; }
    /// <summary>Short file-name prefix for the PDF, e.g. "SaleInvoice-15".</summary>
    public required string FileStem { get; init; }
    public required PrintPaper Paper { get; init; }
    /// <summary>Single-page visual (receipts, slips). Set this OR <see cref="Paginator"/>.</summary>
    public FrameworkElement? Root { get; init; }
    /// <summary>Multi-page content (barcode label sheets).</summary>
    public DocumentPaginator? Paginator { get; init; }
    /// <summary>Optional custom page size in device-independent units (used for Roll paper).</summary>
    public Size? CustomPageSizePx { get; init; }
    /// <summary>Bill / slip: prints with no window at all when DirectPrint is on (labels and reports keep the dialog).</summary>
    public bool Silent { get; init; }
    /// <summary>
    /// Report previews: the user already reviewed the bill and clicked Print, so the Windows print dialog is never shown.
    /// Prints straight to the configured / default physical printer, or saves a PDF when there is none.
    /// </summary>
    public bool NoDialog { get; init; }
}

public enum PrintOutcome
{
    /// <summary>Sent to a printer.</summary>
    Printed,
    /// <summary>Written to a PDF file (no printer, forced, or explicit Save PDF).</summary>
    SavedPdf,
    /// <summary>User cancelled the printer dialog, or the PDF could not be written.</summary>
    NotPrinted,
}

public sealed record PrintResult(PrintOutcome Outcome, string? PdfPath = null)
{
    /// <summary>True when the document left the app (printer or PDF).</summary>
    public bool Done => Outcome != PrintOutcome.NotPrinted;
}

/// <summary>
/// Print configuration (appsettings.json "PrintSettings" section, with env overrides for testing):
/// <list type="bullet">
/// <item><c>PrinterName</c> - printer pre-selected in the print dialog (blank = Windows default).</item>
/// <item><c>PdfFolder</c> - where PDFs are saved (blank = Documents\PerfectWholesaler\Prints).</item>
/// <item><c>AlwaysSavePdf</c> - skip the printer dialog and always save a PDF.</item>
/// </list>
/// Env: <c>PW_PRINT_PDF_DIR</c> overrides PdfFolder, <c>PW_PRINT_FORCE_PDF=1</c> forces AlwaysSavePdf.
/// </summary>
public static class PrintOutputSettings
{
    public static string PrinterName { get; private set; } = string.Empty;
    public static string PdfFolder { get; private set; } = DefaultFolder();
    public static bool AlwaysSavePdf { get; private set; }
    /// <summary>Print straight to the printer with no Windows print dialog (POS counter mode). Default on.</summary>
    public static bool DirectPrint { get; private set; } = true;

    public static void Load(IConfiguration config)
    {
        PrinterName = config["PrintSettings:PrinterName"]?.Trim() ?? string.Empty;
        var folder = config["PrintSettings:PdfFolder"];
        PdfFolder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder() : Environment.ExpandEnvironmentVariables(folder.Trim());
        AlwaysSavePdf = bool.TryParse(config["PrintSettings:AlwaysSavePdf"], out var always) && always;
        DirectPrint = !bool.TryParse(config["PrintSettings:DirectPrint"], out var direct) || direct;

        ApplyLocalOverrides();

        var envDir = Environment.GetEnvironmentVariable("PW_PRINT_PDF_DIR");
        if (!string.IsNullOrWhiteSpace(envDir)) PdfFolder = envDir.Trim();
        if (Environment.GetEnvironmentVariable("PW_PRINT_FORCE_PDF") == "1") AlwaysSavePdf = true;
    }

    // ── Per-PC settings chosen in Settings ▸ Printer Settings ─────────
    // Stored beside the other local files; they override appsettings.json.
    private sealed class LocalPrintFile
    {
        public string? PrinterName { get; set; }
        public string? PdfFolder { get; set; }
        public bool AlwaysSavePdf { get; set; }
        public bool? DirectPrint { get; set; }
    }

    private static string LocalFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PerfectWholesaler", "print-settings.json");

    private static void ApplyLocalOverrides()
    {
        try
        {
            if (!File.Exists(LocalFilePath)) return;
            var f = System.Text.Json.JsonSerializer.Deserialize<LocalPrintFile>(File.ReadAllText(LocalFilePath));
            if (f == null) return;
            PrinterName = f.PrinterName?.Trim() ?? string.Empty;
            PdfFolder = string.IsNullOrWhiteSpace(f.PdfFolder)
                ? DefaultFolder() : Environment.ExpandEnvironmentVariables(f.PdfFolder.Trim());
            AlwaysSavePdf = f.AlwaysSavePdf;
            if (f.DirectPrint.HasValue) DirectPrint = f.DirectPrint.Value;
        }
        catch { /* unreadable file -> keep appsettings values */ }
    }

    /// <summary>Applies and persists the per-PC print choices (blank printer = Windows default, blank folder = default).</summary>
    public static void SaveLocal(string? printerName, string? pdfFolder, bool alwaysSavePdf, bool? directPrint = null)
    {
        PrinterName = printerName?.Trim() ?? string.Empty;
        PdfFolder = string.IsNullOrWhiteSpace(pdfFolder) ? DefaultFolder() : Environment.ExpandEnvironmentVariables(pdfFolder.Trim());
        AlwaysSavePdf = alwaysSavePdf;
        if (directPrint.HasValue) DirectPrint = directPrint.Value;
        Directory.CreateDirectory(Path.GetDirectoryName(LocalFilePath)!);
        File.WriteAllText(LocalFilePath, System.Text.Json.JsonSerializer.Serialize(new LocalPrintFile
        {
            PrinterName = PrinterName,
            PdfFolder = string.IsNullOrWhiteSpace(pdfFolder) ? string.Empty : pdfFolder.Trim(),
            AlwaysSavePdf = alwaysSavePdf,
            DirectPrint = DirectPrint,
        }));
    }

    public static string DefaultPdfFolder => DefaultFolder();

    private static string DefaultFolder() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PerfectWholesaler", "Prints");
}

/// <summary>
/// Single entry point for every print in the desktop app. Replaces the per-window
/// "PrintGuard + PrintDialog" copies and adds the PDF fallback:
/// no (physical) printer installed, or AlwaysSavePdf set -> save a PDF instead of failing.
/// </summary>
public static class PrintOutput
{
    private const double Dpi = 96.0;
    private const double RenderDpi = 192.0;            // 2x - crisp text in the PDF
    private const double ExportRenderDpi = 150.0;      // table exports: readable text, smaller files
    private const double PrinterRenderDpi = 203.0;     // native thermal head resolution (8 dots/mm)
    private const byte MonoThreshold = 170;            // gray < this prints as a black dot (bolder text)
    private const double PtPerUnit = 72.0 / Dpi;
    private const double ThermalWidthUnits = 302;      // 80 mm @ 96 dpi
    private const double ThermalPrintableUnits = 272;  // 72 mm: printable head width of an 80 mm roll (driver media)
    private const double A4W = 210 / 25.4 * 72, A4H = 297 / 25.4 * 72;

    /// <summary>Virtual queues that are not real paper printers.</summary>
    private static readonly string[] VirtualPrinterHints =
        { "pdf", "xps", "onenote", "fax", "document writer", "send to", "snagit", "image writer" };

    /// <summary>Print to a real printer (dialog), or save a PDF when none is available / forced.</summary>
    public static PrintResult Print(PrintJob job)
    {
        if (PrintOutputSettings.AlwaysSavePdf || !HasPhysicalPrinter())
            return SavePdf(job, notify: !job.Silent || job.NoDialog);

        var dlg = new PrintDialog();
        TryPreselectPrinter(dlg);
        if (job.NoDialog && !IsNoDialogTargetUsable(dlg)) return SavePdf(job);
        // Counter bills (job.Silent) skip the dialog only when the target printer is unambiguous;
        // everything else (labels, A4 reports, a missing/virtual printer) keeps the dialog.
        bool silent = job.NoDialog || (job.Silent && PrintOutputSettings.DirectPrint && IsSilentTargetReady(dlg));
        if (!silent && dlg.ShowDialog() != true) return new PrintResult(PrintOutcome.NotPrinted);

        ApplyTicket(dlg, job);
        try
        {
            if (job.Paginator != null)
                dlg.PrintDocument(job.Paginator, job.Title);
            else if (job.Root != null)
                dlg.PrintVisual(BuildPrintVisual(dlg, job), job.Title);
            return new PrintResult(PrintOutcome.Printed);
        }
        catch (Exception ex)
        {
            DialogService.Error($"Printing failed.\n\n{ex.Message}", "Print");
            return new PrintResult(PrintOutcome.NotPrinted);
        }
    }

    /// <summary>
    /// Snapshot the on-screen element into a bitmap and wrap it in a detached visual anchored at (0,0).
    /// Printing the live element directly carries its window offset / scroll position, which on narrow
    /// thermal media pushes the content off the printable area and yields a blank receipt.
    /// </summary>
    private static Visual BuildPrintVisual(PrintDialog dlg, PrintJob job)
    {
        var root = job.Root!;
        root.UpdateLayout();
        double w = root.ActualWidth;
        double h = job.Paper == PrintPaper.Thermal80 ? ContentHeight(root) : root.ActualHeight;
        if (w <= 0 || h <= 0) throw new InvalidOperationException("Nothing to print (content not laid out).");

        // Place content inside the driver's imageable area (some 80 mm drivers keep a left margin).
        var (ox, oy, area) = ImageableArea(dlg);
        double fit = area > 0 && w > area ? area / w : 1.0;
        var target = new Rect(ox, oy, w * fit, h * fit);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            if (job.Paper is PrintPaper.Thermal80 or PrintPaper.Roll)
            {
                // Thermal heads print dots, not greys: render at the head's native dpi and threshold to
                // pure black/white so anti-aliased grey edges don't get dithered into fuzzy text.
                var bmp = ToMonochrome(RenderVisual(root, w, h, fromBounds: true, PrinterRenderDpi));
                RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.NearestNeighbor);
                dc.DrawImage(bmp, target);
            }
            else
            {
                // Laser / inkjet (A4): stay vector via an anchored VisualBrush — crisp at any dpi.
                var brush = new VisualBrush(root)
                {
                    Stretch = Stretch.Fill,
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, 0, w, h),
                };
                dc.DrawRectangle(brush, null, target);
            }
        }
        return dv;
    }

    /// <summary>Imageable origin + width of the selected queue/ticket; falls back to the dialog's page width.</summary>
    private static (double OriginX, double OriginY, double Width) ImageableArea(PrintDialog dlg)
    {
        try
        {
            var area = dlg.PrintQueue?.GetPrintCapabilities(dlg.PrintTicket)?.PageImageableArea;
            if (area != null && area.ExtentWidth > 0)
                return (area.OriginWidth, area.OriginHeight, area.ExtentWidth);
        }
        catch { /* driver without capabilities - use page width */ }
        return (0, 0, dlg.PrintableAreaWidth);
    }

    /// <summary>
    /// True when a bill job will leave the app with no window at all: printed straight to the
    /// configured printer (DirectPrint + ready target), or saved as a PDF (forced / no printer).
    /// </summary>
    public static bool RunsWithoutWindow()
    {
        if (PrintOutputSettings.AlwaysSavePdf || !HasPhysicalPrinter()) return true;
        if (!PrintOutputSettings.DirectPrint) return false;
        var dlg = new PrintDialog();
        TryPreselectPrinter(dlg);
        return IsSilentTargetReady(dlg);
    }

    /// <summary>
    /// Auto-print bill windows: when the job runs with no dialog, lay the window out off-screen
    /// (it must exist to render) so the cashier never sees a preview flash.
    /// </summary>
    public static void HideWhenAutomatic(Window window, bool autoPrint)
    {
        if (!autoPrint || !RunsWithoutWindow()) return;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = OffScreenPosition;
        window.Top = OffScreenPosition;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
    }

    private const double OffScreenPosition = -32000;

    /// <summary>
    /// Silent printing needs an unambiguous physical target: the configured printer must exist,
    /// or (none configured) the Windows default must be a real printer. Otherwise show the dialog.
    /// </summary>
    private static bool IsSilentTargetReady(PrintDialog dlg)
    {
        try
        {
            var queue = dlg.PrintQueue;
            if (queue == null || IsVirtual(queue.Name) || IsVirtual(queue.FullName)) return false;
            var wanted = PrintOutputSettings.PrinterName;
            bool isTarget = string.IsNullOrWhiteSpace(wanted)
                || string.Equals(queue.Name, wanted, StringComparison.OrdinalIgnoreCase);
            // Disconnected / offline / paper-out: show the dialog so the cashier knows it did not print.
            return isTarget && Services.PrinterStatusMonitor.AllowsSilentPrint();
        }
        catch { return false; }
    }

    /// <summary>
    /// Dialog-free print target for report previews: the configured printer, else the Windows default,
    /// as long as it is a real printer. A virtual / missing default (or an offline printer the user
    /// declines to wait for) falls back to a PDF instead of opening the Windows dialog.
    /// </summary>
    private static bool IsNoDialogTargetUsable(PrintDialog dlg)
    {
        try
        {
            var queue = dlg.PrintQueue;
            if (queue == null || IsVirtual(queue.Name) || IsVirtual(queue.FullName)) return false;
            return Services.PrinterStatusMonitor.AllowsSilentPrint()
                || !DialogService.Confirm(
                    $"The printer \"{queue.Name}\" looks offline or out of paper.\n\nSave the bill as a PDF instead?",
                    "Print");
        }
        catch { return false; }
    }

    /// <summary>Name + full name of every installed queue; disposes the spooler handles it opens.</summary>
    private static List<(string Name, string FullName)> ListQueues()
    {
        var result = new List<(string, string)>();
        using var server = new LocalPrintServer();
        using var queues = server.GetPrintQueues();
        foreach (var q in queues)
            using (q) result.Add((q.Name, q.FullName));
        return result;
    }

    private const double PreviewRenderDpi = 110.0;

    /// <summary>Page bitmaps of a job for an on-screen preview (generic <c>PrintPreviewWindow</c>).</summary>
    public static IReadOnlyList<BitmapSource> RenderPreviewPages(PrintJob job)
        => RenderPages(job, PreviewRenderDpi).Select(p => p.Bitmap).ToList();

    /// <summary>Hard black/white threshold (no dithering) for thermal output.</summary>
    private static BitmapSource ToMonochrome(BitmapSource src)
    {
        var gray = new FormatConvertedBitmap(src, PixelFormats.Gray8, null, 0);
        int stride = gray.PixelWidth;
        var px = new byte[stride * gray.PixelHeight];
        gray.CopyPixels(px, stride, 0);
        for (int i = 0; i < px.Length; i++) px[i] = px[i] < MonoThreshold ? (byte)0 : (byte)255;
        var bw = BitmapSource.Create(gray.PixelWidth, gray.PixelHeight, src.DpiX, src.DpiY, PixelFormats.Gray8, null, px, stride);
        bw.Freeze();
        return bw;
    }

    /// <summary>Always write a PDF (explicit "Save PDF" button, or the no-printer fallback).</summary>
    /// <remarks><paramref name="notify"/> = false saves quietly (automatic bill flow); the explicit button offers to open the file.</remarks>
    public static PrintResult SavePdf(PrintJob job, bool notify = true)
    {
        try
        {
            var folder = Path.Combine(PrintOutputSettings.PdfFolder, DateTime.Now.ToString("yyyy-MM-dd"));
            var path = Path.Combine(folder, $"{SafeName(job.FileStem)}_{DateTime.Now:HHmmss}.pdf");
            Directory.CreateDirectory(folder);
            SavePdfTo(job, path, RenderDpi);
            if (notify && DialogService.Confirm($"The document was saved as a PDF:\n\n{path}\n\nOpen it now?", "Saved as PDF"))
                OpenFile(path);
            return new PrintResult(PrintOutcome.SavedPdf, path);
        }
        catch (Exception ex)
        {
            DialogService.Error($"Could not save the PDF.\n\n{ex.Message}", "Print");
            return new PrintResult(PrintOutcome.NotPrinted);
        }
    }

    /// <summary>
    /// Renders the job to a PDF at <paramref name="path"/> with no dialog and no folder logic
    /// (the caller picked the location). Throws on failure; returns the written path.
    /// </summary>
    public static string SavePdfTo(PrintJob job, string path, double renderDpi = ExportRenderDpi)
    {
        SimplePdfWriter.Save(path, job.Title, RenderPages(job, renderDpi));
        return path;
    }

    /// <summary>True when at least one non-virtual print queue exists (PDF / XPS / OneNote writers do not count).</summary>
    public static bool HasPhysicalPrinter()
    {
        try
        {
            return ListQueues().Any(q => !IsVirtual(q.Name) && !IsVirtual(q.FullName));
        }
        catch
        {
            return false; // spooler unavailable -> PDF is the safe output
        }
    }

    /// <summary>Names of the installed real (non-virtual) printers.</summary>
    public static IReadOnlyList<string> GetPhysicalPrinterNames()
    {
        try
        {
            return ListQueues()
                .Where(q => !IsVirtual(q.Name) && !IsVirtual(q.FullName))
                .Select(q => q.Name).OrderBy(n => n).ToList();
        }
        catch { return Array.Empty<string>(); }
    }

    /// <summary>One-line live status for the billing screens ("Printer: …" value).</summary>
    public static string StatusText()
    {
        if (PrintOutputSettings.AlwaysSavePdf) return "Save as PDF";
        if (!string.IsNullOrWhiteSpace(PrintOutputSettings.PrinterName)
            && GetPhysicalPrinterNames().Contains(PrintOutputSettings.PrinterName, StringComparer.OrdinalIgnoreCase))
            return PrintOutputSettings.PrinterName;
        return HasPhysicalPrinter() ? "Ready" : "No printer - PDF";
    }

    /// <summary>True for PDF / XPS / OneNote style queues that do not put ink on paper.</summary>
    public static bool IsVirtualPrinter(string? name) => IsVirtual(name);

    private static bool IsVirtual(string? name)
        => !string.IsNullOrEmpty(name) &&
           VirtualPrinterHints.Any(h => name.Contains(h, StringComparison.OrdinalIgnoreCase));

    private static void TryPreselectPrinter(PrintDialog dlg)
    {
        var wanted = PrintOutputSettings.PrinterName;
        if (string.IsNullOrWhiteSpace(wanted)) return;
        try
        {
            // Opened by name — throws when the printer no longer exists. The dialog owns the queue.
            dlg.PrintQueue = new PrintQueue(new LocalPrintServer(), wanted);
        }
        catch { /* missing printer: keep the Windows default */ }
    }

    private static void ApplyTicket(PrintDialog dlg, PrintJob job)
    {
        try
        {
            dlg.PrintTicket.PageMediaSize = job.Paper switch
            {
                PrintPaper.A4 => new PageMediaSize(PageMediaSizeName.ISOA4),
                PrintPaper.Roll when job.CustomPageSizePx.HasValue =>
                    new PageMediaSize(job.CustomPageSizePx.Value.Width, job.CustomPageSizePx.Value.Height),
                _ => new PageMediaSize(ThermalPrintableUnits, Math.Max(100, job.Root == null ? 800 : ContentHeight(job.Root))),
            };
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { /* driver without that media entry - proceed with its defaults */ }
    }

    /// <summary>
    /// Natural content height of a thermal receipt. A receipt hosted in a ScrollViewer is stretched to the
    /// viewport (ActualHeight), which would make the roll as tall as the window - DesiredSize is the real height.
    /// </summary>
    private static double ContentHeight(FrameworkElement root)
        => root.DesiredSize.Height > 0 ? Math.Min(root.ActualHeight, root.DesiredSize.Height) : root.ActualHeight;

    // ── PDF rendering ───────────────────────────────────────────────

    private static List<PdfPageImage> RenderPages(PrintJob job, double renderDpi = RenderDpi)
    {
        var pages = new List<PdfPageImage>();
        if (job.Paginator != null)
        {
            var pag = job.Paginator;
            pag.ComputePageCount();
            for (int i = 0; i < pag.PageCount; i++)
            {
                using var page = pag.GetPage(i);
                var bmp = RenderVisual(page.Visual, page.Size.Width, page.Size.Height, fromBounds: false, renderDpi);
                pages.Add(new PdfPageImage
                {
                    Bitmap = bmp,
                    PageWidthPt = page.Size.Width * PtPerUnit,
                    PageHeightPt = page.Size.Height * PtPerUnit,
                    ImageWidthPt = page.Size.Width * PtPerUnit,
                });
            }
            return pages;
        }

        var root = job.Root ?? throw new InvalidOperationException("Print job has no content.");
        root.UpdateLayout();
        double w = root.ActualWidth, h = job.Paper == PrintPaper.Thermal80 ? ContentHeight(root) : root.ActualHeight;
        var image = RenderVisual(root, w, h, fromBounds: true, renderDpi);

        double imgWidthPt = w * PtPerUnit;
        switch (job.Paper)
        {
            case PrintPaper.Thermal80:
            case PrintPaper.Roll:
                pages.Add(new PdfPageImage { Bitmap = image, PageWidthPt = imgWidthPt, PageHeightPt = h * PtPerUnit, ImageWidthPt = imgWidthPt });
                break;
            default:
            {
                var (pw, ph) = (A4W, A4H);
                // Shrink (never enlarge) so content wider/taller than the sheet still fits.
                double fit = Math.Min(1.0, Math.Min(pw / imgWidthPt, ph / (h * PtPerUnit)));
                pages.Add(new PdfPageImage { Bitmap = image, PageWidthPt = pw, PageHeightPt = ph, ImageWidthPt = imgWidthPt * fit });
                break;
            }
        }
        return pages;
    }

    private static BitmapSource RenderVisual(Visual visual, double width, double height, bool fromBounds, double renderDpi)
    {
        double scale = renderDpi / Dpi;
        int pw = Math.Max(1, (int)Math.Ceiling(width * scale));
        int ph = Math.Max(1, (int)Math.Ceiling(height * scale));

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            if (fromBounds)
            {
                // Draw the element from its own top-left, ignoring Margin / parent offsets.
                var bounds = VisualTreeHelper.GetDescendantBounds(visual);
                var brush = new VisualBrush(visual)
                {
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                    Viewbox = bounds,
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewport = new Rect(0, 0, bounds.Width, bounds.Height),
                    ViewportUnits = BrushMappingMode.Absolute,
                };
                dc.DrawRectangle(brush, null, new Rect(0, 0, bounds.Width, bounds.Height));
            }
            else
            {
                dc.DrawRectangle(new VisualBrush(visual), null, new Rect(0, 0, width, height));
            }
        }

        var rtb = new RenderTargetBitmap(pw, ph, renderDpi, renderDpi, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private static string SafeName(string s)
    {
        var bad = Path.GetInvalidFileNameChars();
        var clean = new string(s.Select(c => bad.Contains(c) || c == ' ' ? '-' : c).ToArray());
        return string.IsNullOrWhiteSpace(clean) ? "Print" : clean;
    }

    /// <summary>Opens the folder holding saved PDFs (used by the "Open PDF folder" actions).</summary>
    /// <summary>Prints (or saves as PDF) a small 80 mm test slip so the printer setup can be checked.</summary>
    public static PrintResult PrintTestPage()
    {
        var text = new TextBlock
        {
            Text = "PRINTER TEST\n------------------------\nPerfect Wholesaler POS\n" +
                   $"{DateTime.Now:dd/MM/yyyy HH:mm}\nOutput: {StatusText()}\n------------------------\nIf you can read this, printing works.",
            FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap,
        };
        var root = new Border { Width = ThermalWidthUnits, Background = Brushes.White, Padding = new Thickness(12), Child = text };
        root.Measure(new Size(ThermalWidthUnits, double.PositiveInfinity));
        root.Arrange(new Rect(root.DesiredSize));
        root.UpdateLayout();
        return Print(new PrintJob { Title = "Printer Test", FileStem = "PrinterTest", Paper = PrintPaper.Thermal80, Root = root });
    }

    private static void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* no PDF viewer installed - the path was already shown */ }
    }

    public static void OpenPdfFolder()
    {
        try
        {
            Directory.CreateDirectory(PrintOutputSettings.PdfFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{PrintOutputSettings.PdfFolder}\"") { UseShellExecute = true });
        }
        catch { /* best effort */ }
    }
}
