using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using POS.Client.Constants;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace POS.Client.Helpers;

/// <summary>
/// Prints a server-built A4 PDF through the normal <see cref="PrintOutput"/> pipeline: each page is rendered by
/// Windows at printer resolution and handed over as one page, so the paper copy is the same file as the PDF.
/// Pages are kept compressed and decoded one at a time to keep long ledgers light on memory.
/// </summary>
public sealed class PdfPagesPaginator : DocumentPaginator
{
    private const double RenderDpi = 300;
    private const double DipPerInch = 96;

    private readonly IReadOnlyList<byte[]> _pages;

    private PdfPagesPaginator(IReadOnlyList<byte[]> pages) => _pages = pages;

    public static async Task<PdfPagesPaginator> CreateAsync(byte[] pdf)
    {
        if (pdf is not { Length: > 0 }) throw new InvalidOperationException("The PDF is empty.");

        using var source = new MemoryStream(pdf);
        var document = await PdfDocument.LoadFromStreamAsync(source.AsRandomAccessStream());
        var options = new PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Round(PrintLayout.A4WidthDip / DipPerInch * RenderDpi),
            DestinationHeight = (uint)Math.Round(PrintLayout.A4HeightDip / DipPerInch * RenderDpi),
        };

        var pages = new List<byte[]>((int)document.PageCount);
        for (uint i = 0; i < document.PageCount; i++)
        {
            using var page = document.GetPage(i);
            using var output = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(output, options);
            output.Seek(0);
            using var buffer = new MemoryStream();
            await output.AsStreamForRead().CopyToAsync(buffer);
            pages.Add(buffer.ToArray());
        }
        return new PdfPagesPaginator(pages);
    }

    public override bool IsPageCountValid => true;
    public override int PageCount => _pages.Count;
    public override Size PageSize { get; set; } = new(PrintLayout.A4WidthDip, PrintLayout.A4HeightDip);
    public override IDocumentPaginatorSource? Source => null;

    /// <summary>Pages are already counted. The base method asks for page int.MaxValue to force pagination.</summary>
    public override void ComputePageCount() { }

    public override DocumentPage GetPage(int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= _pages.Count) return DocumentPage.Missing;

        var image = new BitmapImage();
        using (var stream = new MemoryStream(_pages[pageNumber]))
        {
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
        }
        image.Freeze();

        var bounds = new Rect(PageSize);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawImage(image, bounds);
        return new DocumentPage(visual, PageSize, bounds, bounds);
    }
}
