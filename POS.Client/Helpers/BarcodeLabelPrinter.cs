using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZXing;
using ZXing.Windows.Compatibility;

namespace POS.Client.Helpers;

/// <summary>
/// A printable barcode label size. Width/height are physical millimetres;
/// <see cref="Columns"/> is how many labels fit across one printed row.
/// </summary>
public sealed class BarcodeLabelSize
{
    public string Display { get; }
    public double WidthMm { get; }
    public double HeightMm { get; }
    public int Columns { get; }

    public BarcodeLabelSize(string display, double widthMm, double heightMm, int columns)
    {
        Display = display;
        WidthMm = widthMm;
        HeightMm = heightMm;
        Columns = columns;
    }

    public override string ToString() => Display;
}

/// <summary>Flat data for a single product's labels (already resolved to display text).</summary>
public sealed class BarcodeLabelItem
{
    public string Name { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string PriceText { get; init; } = string.Empty;
    public int Quantity { get; init; }
}

/// <summary>
/// Shared barcode-label rendering and printing. Reused by the single-product
/// (<c>BarcodePrintWindow</c>) and multi-product (<c>BulkBarcodeWindow</c>) screens
/// so label layout stays identical everywhere.
/// </summary>
public static class BarcodeLabelPrinter
{
    // 1 mm = 3.7795275591 device-independent pixels at 96 DPI.
    private const double MmToPx = 3.7795275591;

    // Hardcoded A4 sheet (forced at print level, not taken from the printer driver).
    private const double A4WidthMm = 210.0;   // 21.0 cm
    private const double A4HeightMm = 297.0;  // 29.7 cm

    // Inter-sticker gaps and top/bottom margin (millimetres).
    // Horizontal margin is derived per size so the grid is centered on the sheet.
    // Row gap is 1 mm: 14 rows × 20 mm + 13 × 1 mm + 2 × 2 mm = 297 mm → exactly 56 (14×4) per A4.
    private const double PageMarginVerticalMm = 2;  // top & bottom
    private const double ColumnGapMm = 2;           // horizontal gap between stickers
    private const double RowGapMm = 1;              // vertical gap between stickers

    // Barcode bars span 35 mm horizontally on a 48 mm sticker (centered, margin each side).
    private const double BarcodeWidthMm = 35;

    public const string DefaultBusinessName = "PERFECT WHOLESALER";

    /// <summary>Supported label stocks, ordered to match legacy combo indexes.</summary>
    public static readonly IReadOnlyList<BarcodeLabelSize> LabelSizes = new[]
    {
        new BarcodeLabelSize("48 × 20 mm (4 cols)", 48, 20, 4),
        new BarcodeLabelSize("66 × 35 mm (3 cols)", 66, 35, 3),
        new BarcodeLabelSize("50 × 30 mm (4 cols)", 50, 30, 4),
        new BarcodeLabelSize("70 × 40 mm (2 cols)", 70, 40, 2),
    };

    /// <summary>Renders a CODE_128 barcode as a frozen, shareable image. Null when code is blank.</summary>
    public static BitmapImage? GenerateBarcodeImage(string? code, int width = 240, int height = 34)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        var writer = new BarcodeWriter
        {
            Format = BarcodeFormat.CODE_128,
            Options = new ZXing.Common.EncodingOptions
            {
                Height = height,
                Width = width,
                Margin = 0,
                PureBarcode = true
            }
        };

        using var bitmap = writer.Write(code);
        using var stream = new System.IO.MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        stream.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze(); // shareable across many Image elements in the print document
        return image;
    }

    /// <summary>
    /// Shows the system print dialog and prints every item's labels (qty respected),
    /// laid out in a grid for the chosen <paramref name="size"/>.
    /// Returns false if there is nothing to print or the user cancels.
    /// </summary>
    public static bool Print(
        IEnumerable<BarcodeLabelItem> items,
        BarcodeLabelSize size,
        string businessName = DefaultBusinessName)
    {
        var toPrint = items.Where(i => i.Quantity > 0).ToList();
        if (toPrint.Count == 0)
        {
            MessageBox.Show("Nothing to print. Set a print quantity of at least 1.",
                "Barcode", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return false;

        double labelWidth = size.WidthMm * MmToPx;
        double labelHeight = size.HeightMm * MmToPx;
        double columnGap = ColumnGapMm * MmToPx;
        double rowGap = RowGapMm * MmToPx;
        int columns = size.Columns;

        // Hardcoded A4 sheet — independent of the selected printer's reported area.
        double pageWidth = A4WidthMm * MmToPx;
        double pageHeight = A4HeightMm * MmToPx;

        // Gaps sit *between* stickers only (no trailing gap), so the grid block is
        // exactly this wide; the leftover horizontal space is split into equal side
        // margins to center the grid on the sheet.
        double gridWidth = columns * labelWidth + (columns - 1) * columnGap;
        double sideMargin = Math.Max(0, (pageWidth - gridWidth) / 2);
        double topMargin = PageMarginVerticalMm * MmToPx;

        var doc = new FlowDocument
        {
            ColumnWidth = pageWidth,
            PageWidth = pageWidth,
            PageHeight = pageHeight,
            PagePadding = new Thickness(sideMargin, topMargin, sideMargin, topMargin),
            FontFamily = new FontFamily("Segoe UI"),
            Foreground = Brushes.Black
        };

        var table = new Table { CellSpacing = 0, Margin = new Thickness(0), Padding = new Thickness(0) };
        for (int c = 0; c < columns; c++)
            // First column is the bare label width; later columns also carry the
            // inter-column gap so the grid stays perfectly aligned.
            table.Columns.Add(new TableColumn
            {
                Width = new GridLength(c == 0 ? labelWidth : labelWidth + columnGap)
            });

        var rowGroup = new TableRowGroup();
        TableRow? currentRow = null;
        int printed = 0;

        foreach (var item in toPrint)
        {
            var barcode = GenerateBarcodeImage(item.Barcode);
            for (int q = 0; q < item.Quantity; q++)
            {
                int col = printed % columns;
                bool firstRow = printed < columns;
                if (col == 0)
                {
                    currentRow = new TableRow();
                    rowGroup.Rows.Add(currentRow);
                }

                var sticker = CreateSticker(labelWidth, labelHeight, businessName, item, barcode);
                // Gap before this sticker: left for every column past the first,
                // top for every row past the first. No trailing gaps → exact fit.
                var container = new BlockUIContainer(sticker)
                {
                    Margin = new Thickness(col == 0 ? 0 : columnGap, firstRow ? 0 : rowGap, 0, 0)
                };
                currentRow!.Cells.Add(new TableCell(container) { Padding = new Thickness(0) });
                printed++;
            }
        }

        table.RowGroups.Add(rowGroup);
        doc.Blocks.Add(table);

        // Force the print ticket to A4 so the driver uses the full 210 × 297 mm sheet.
        try { dlg.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4); }
        catch { /* driver without explicit A4 entry — page geometry above still applies */ }

        var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        paginator.PageSize = new Size(pageWidth, pageHeight);
        dlg.PrintDocument(paginator, "Print Barcode Labels");
        return true;
    }

    /// <summary>Builds one label sticker: business name, barcode image, then product name + price.</summary>
    public static UIElement CreateSticker(
        double width,
        double height,
        string businessName,
        BarcodeLabelItem item,
        BitmapSource? barcode)
    {
        // Scale all type/spacing to the label height so small stocks (e.g. 48 × 20 mm)
        // stay legible without clipping, while larger stocks keep their look (35 mm = scale 1).
        double scale = Math.Clamp(height / (35.0 * MmToPx), 0.5, 1.3);

        var border = new Border
        {
            Width = width,
            Height = height,
            Padding = new Thickness(10 * scale, 5 * scale, 10 * scale, 5 * scale),
            Background = Brushes.White,
            BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(0.5)
        };

        // Auto rows + vertically-centered grid so the whole stack sits in the
        // middle of the sticker (business name, barcode, then name + price).
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var businessText = new TextBlock
        {
            Text = businessName,
            FontWeight = FontWeights.Bold,
            FontSize = 13 * scale + 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 2 * scale)
        };
        grid.Children.Add(businessText);
        Grid.SetRow(businessText, 0);

        if (barcode != null)
        {
            // Fixed 40 mm bar width, centered, clamped to the inner area so it never
            // overflows narrower stocks. Fill stretches X/Y independently — fine for bars.
            double innerWidth = width - 2 * (10 * scale);
            double barcodeWidth = Math.Min(BarcodeWidthMm * MmToPx, innerWidth);
            var img = new Image
            {
                Source = barcode,
                Stretch = Stretch.Fill,
                Width = barcodeWidth,
                Height = height * 0.34, // bar height — leave room for text
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2 * scale, 0, 2 * scale)
            };
            grid.Children.Add(img);
            Grid.SetRow(img, 1);
        }

        var bottomGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2 * scale, 0, 0)
        };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameText = new TextBlock
        {
            Text = item.Name,
            FontWeight = FontWeights.Bold,
            FontSize = 18 * scale,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = width * 0.65,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        bottomGrid.Children.Add(nameText);
        Grid.SetColumn(nameText, 0);

        var priceText = new TextBlock
        {
            Text = item.PriceText,
            FontWeight = FontWeights.Bold,
            FontSize = 20 * scale,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6 * scale, 0, 0, 0)
        };
        bottomGrid.Children.Add(priceText);
        Grid.SetColumn(priceText, 1);

        grid.Children.Add(bottomGrid);
        Grid.SetRow(bottomGrid, 2);

        border.Child = grid;
        return border;
    }
}
