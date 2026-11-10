using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace POS.Client.Helpers;

/// <summary>One PDF page: a bitmap drawn at the top-left of a page of the given size (PDF points).</summary>
public sealed class PdfPageImage
{
    public required BitmapSource Bitmap { get; init; }
    /// <summary>Page width in PDF points (1/72 inch).</summary>
    public required double PageWidthPt { get; init; }
    /// <summary>Page height in PDF points (1/72 inch).</summary>
    public required double PageHeightPt { get; init; }
    /// <summary>Width the bitmap occupies on the page, in points (height follows the bitmap aspect ratio).</summary>
    public required double ImageWidthPt { get; init; }
}

/// <summary>
/// Minimal dependency-free PDF writer: every page is a single full-colour image
/// (Flate-compressed RGB). Used to save exactly what the print preview shows
/// when no printer is available, so receipts can be reviewed / shared as PDF.
/// </summary>
public static class SimplePdfWriter
{
    public static void Save(string path, string title, IReadOnlyList<PdfPageImage> pages)
    {
        if (pages.Count == 0) throw new ArgumentException("A PDF needs at least one page.", nameof(pages));

        using var ms = new MemoryStream();
        var offsets = new List<long>();

        void Write(string s) { var b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); }
        void BeginObj(int id) { offsets.Add(ms.Position); Write($"{id} 0 obj\n"); }
        void EndObj() => Write("endobj\n");

        Write("%PDF-1.4\n%âãÏÓ\n");

        // Object numbering: 1 = catalog, 2 = pages tree, 3 = info, then 3 objects per page.
        int FirstPageObj(int i) => 4 + i * 3;
        var kids = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => $"{FirstPageObj(i)} 0 R"));

        BeginObj(1); Write("<< /Type /Catalog /Pages 2 0 R >>\n"); EndObj();
        BeginObj(2); Write($"<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>\n"); EndObj();
        BeginObj(3); Write($"<< /Title ({EscapeAscii(title)}) /Producer (Perfect Wholesaler POS) >>\n"); EndObj();

        for (int i = 0; i < pages.Count; i++)
        {
            var pg = pages[i];
            int pageObj = FirstPageObj(i), contentObj = pageObj + 1, imageObj = pageObj + 2;

            var bmp = pg.Bitmap;
            double imgW = pg.ImageWidthPt;
            double imgH = imgW * bmp.PixelHeight / bmp.PixelWidth;
            double y = pg.PageHeightPt - imgH;              // top-aligned
            var content = Encoding.ASCII.GetBytes(
                $"q\n{F(imgW)} 0 0 {F(imgH)} 0 {F(y)} cm\n/Im0 Do\nQ\n");

            BeginObj(pageObj);
            Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(pg.PageWidthPt)} {F(pg.PageHeightPt)}] " +
                  $"/Resources << /XObject << /Im0 {imageObj} 0 R >> >> /Contents {contentObj} 0 R >>\n");
            EndObj();

            BeginObj(contentObj);
            Write($"<< /Length {content.Length} >>\nstream\n");
            ms.Write(content, 0, content.Length);
            Write("\nendstream\n");
            EndObj();

            var rgb = ToCompressedRgb(bmp);
            BeginObj(imageObj);
            Write($"<< /Type /XObject /Subtype /Image /Width {bmp.PixelWidth} /Height {bmp.PixelHeight} " +
                  $"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {rgb.Length} >>\nstream\n");
            ms.Write(rgb, 0, rgb.Length);
            Write("\nendstream\n");
            EndObj();
        }

        long xrefPos = ms.Position;
        int total = offsets.Count + 1;
        Write($"xref\n0 {total}\n0000000000 65535 f \n");
        foreach (var off in offsets) Write($"{off:D10} 00000 n \n");
        Write($"trailer\n<< /Size {total} /Root 1 0 R /Info 3 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ms.ToArray());
    }

    private static byte[] ToCompressedRgb(BitmapSource source)
    {
        var bgr = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
        int w = bgr.PixelWidth, h = bgr.PixelHeight, stride = w * 3;
        var px = new byte[stride * h];
        bgr.CopyPixels(px, stride, 0);
        for (int i = 0; i < px.Length; i += 3) (px[i], px[i + 2]) = (px[i + 2], px[i]); // BGR -> RGB

        using var outMs = new MemoryStream();
        using (var z = new ZLibStream(outMs, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(px, 0, px.Length);
        return outMs.ToArray();
    }

    private static string F(double d) => d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static string EscapeAscii(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s)
        {
            if (c is '(' or ')' or '\\') sb.Append('\\').Append(c);
            else if (c >= 32 && c < 127) sb.Append(c);
            else sb.Append('?');
        }
        return sb.ToString();
    }
}
