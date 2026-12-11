using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Labels;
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

    /// <summary>Blanks every price on the label. Set only through <see cref="LabelPricePolicy.EffectiveHide"/>.</summary>
    public bool HidePrice { get; init; }

    // Optional richer fields for configurable label elements (cost fields strictly excluded)
    public decimal? Mrp { get; init; }
    public decimal? RetailRate { get; init; }
    public string? Unit { get; init; }
    public string? HsnCode { get; init; }
    public decimal? GstPercent { get; init; }
    public string? Sku { get; init; }
    public DateTime? PackedDate { get; init; }

    public static BarcodeLabelItem FromProduct(Models.Product product, int quantity = 1, bool hidePrice = false)
    {
        var retail = LabelPricePolicy.RetailOnly(product.RetailRate);
        return new BarcodeLabelItem
        {
            Name = product.Name,
            Barcode = product.Barcode,
            PriceText = LabelPricePolicy.PriceText(retail),
            HidePrice = hidePrice,
            Quantity = quantity,
            Mrp = product.Mrp > 0 ? product.Mrp : null,
            RetailRate = retail,
            Unit = product.Unit,
            HsnCode = product.HsnCode,
            GstPercent = product.GstPercent > 0 ? product.GstPercent : null,
            Sku = product.Id,
            PackedDate = POS.Client.Helpers.IstDateTime.Today
        };
    }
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

    /// <summary>Renders a barcode as a frozen, shareable image with requested symbology. Null when code is blank.</summary>
    public static BitmapImage? GenerateBarcodeImage(
        string? code,
        BarcodeSymbology symbology = BarcodeSymbology.Code128,
        int width = 240,
        int height = 34,
        bool pureBarcode = true)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        var (_, _, resolvedSymbology) = LabelTemplateValidator.ValidateBarcode(code, symbology);
        var zxingFormat = resolvedSymbology switch
        {
            BarcodeSymbology.Ean13 => BarcodeFormat.EAN_13,
            BarcodeSymbology.Code39 => BarcodeFormat.CODE_39,
            BarcodeSymbology.QrCode => BarcodeFormat.QR_CODE,
            _ => BarcodeFormat.CODE_128
        };

        try
        {
            var writer = new BarcodeWriter
            {
                Format = zxingFormat,
                Options = new ZXing.Common.EncodingOptions
                {
                    Height = height,
                    Width = width,
                    Margin = 0,
                    PureBarcode = pureBarcode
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
        catch
        {
            // Graceful fallback to Code 128 if format failed
            if (zxingFormat != BarcodeFormat.CODE_128)
            {
                return GenerateBarcodeImage(code, BarcodeSymbology.Code128, width, height, pureBarcode);
            }
            return null;
        }
    }

    /// <summary>Renders a CODE_128 barcode as a frozen, shareable image. Null when code is blank.</summary>
    public static BitmapImage? GenerateBarcodeImage(string? code, int width, int height)
        => GenerateBarcodeImage(code, BarcodeSymbology.Code128, width, height, true);

    /// <summary>
    /// Legacy wrapper: maps BarcodeLabelSize to matching built-in template and prints.
    /// Preserves existing public API so callers do not break.
    /// </summary>
    public static bool Print(
        IEnumerable<BarcodeLabelItem> items,
        BarcodeLabelSize size,
        string businessName = DefaultBusinessName)
    {
        var template = BuiltInLabelTemplates.All.FirstOrDefault(t =>
            Math.Abs(t.WidthMm - size.WidthMm) < 0.1 &&
            Math.Abs(t.HeightMm - size.HeightMm) < 0.1 &&
            t.Columns == size.Columns)
            ?? BuiltInLabelTemplates.Create48x20();

        return Print(items, template, businessName);
    }

    /// <summary>
    /// Template-driven print: lays out labels in an A4 grid or Roll mode and sends to printer / PDF.
    /// </summary>
    public static bool Print(
        IEnumerable<BarcodeLabelItem> items,
        LabelTemplate template,
        string businessName = DefaultBusinessName,
        string? storeName = null)
    {
        var toPrint = items.Where(i => i.Quantity > 0).ToList();
        if (toPrint.Count == 0)
        {
            MessageBox.Show("Nothing to print. Set a print quantity of at least 1.",
                "Barcode", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        var layout = SheetLayoutCalculator.Calculate(template);

        if (template.PaperKind == LabelPaperKind.Roll)
        {
            var pages = new List<UIElement>();
            foreach (var item in toPrint)
            {
                for (int q = 0; q < item.Quantity; q++)
                {
                    pages.Add(LabelRenderer.Build(template, item, businessName, storeName));
                }
            }

            var paginator = new LabelListPaginator(pages, new Size(layout.PageWidthPx, layout.PageHeightPx));
            var printResult = PrintOutput.Print(new PrintJob
            {
                DocumentKey = POS.Client.Constants.PrintDocKeys.BarcodeLabels,
                Title = "Print Barcode Labels",
                FileStem = "BarcodeLabels",
                Paper = PrintPaper.Roll,
                CustomPageSizePx = new Size(layout.PageWidthPx, layout.PageHeightPx),
                Paginator = paginator
            });
            return printResult.Done;
        }

        // Standard Sheet (A4) FlowDocument Table
        var doc = new FlowDocument
        {
            ColumnWidth = layout.PageWidthPx,
            PageWidth = layout.PageWidthPx,
            PageHeight = layout.PageHeightPx,
            PagePadding = new Thickness(layout.LeftMarginPx, layout.TopMarginPx, layout.RightMarginPx, layout.BottomMarginPx),
            FontFamily = new FontFamily(LabelDesignerConstants.DefaultFontFamily),
            Foreground = Brushes.Black
        };

        var table = new Table { CellSpacing = 0, Margin = new Thickness(0), Padding = new Thickness(0) };
        for (int c = 0; c < layout.Columns; c++)
        {
            table.Columns.Add(new TableColumn
            {
                Width = new GridLength(c == 0 ? layout.LabelWidthPx : layout.LabelWidthPx + layout.ColumnGapPx)
            });
        }

        var rowGroup = new TableRowGroup();
        TableRow? currentRow = null;
        int printed = 0;

        foreach (var item in toPrint)
        {
            for (int q = 0; q < item.Quantity; q++)
            {
                int col = printed % layout.Columns;
                bool firstRow = printed < layout.Columns;
                if (col == 0)
                {
                    currentRow = new TableRow();
                    rowGroup.Rows.Add(currentRow);
                }

                var sticker = LabelRenderer.Build(template, item, businessName, storeName);
                var container = new BlockUIContainer(sticker)
                {
                    Margin = new Thickness(col == 0 ? 0 : layout.ColumnGapPx, firstRow ? 0 : layout.RowGapPx, 0, 0)
                };
                currentRow!.Cells.Add(new TableCell(container) { Padding = new Thickness(0) });
                printed++;
            }
        }

        table.RowGroups.Add(rowGroup);
        doc.Blocks.Add(table);

        var sheetPaginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        sheetPaginator.PageSize = new Size(layout.PageWidthPx, layout.PageHeightPx);

        var result = PrintOutput.Print(new PrintJob
        {
            DocumentKey = POS.Client.Constants.PrintDocKeys.BarcodeLabels,
            Title = "Print Barcode Labels",
            FileStem = "BarcodeLabels",
            Paper = PrintPaper.A4,
            Paginator = sheetPaginator
        });
        return result.Done;
    }

    private sealed class LabelListPaginator : DocumentPaginator
    {
        private readonly IReadOnlyList<UIElement> _elements;
        private Size _pageSize;

        public LabelListPaginator(IReadOnlyList<UIElement> elements, Size pageSize)
        {
            _elements = elements;
            _pageSize = pageSize;
        }

        public override bool IsPageCountValid => true;
        public override int PageCount => _elements.Count;
        public override Size PageSize { get => _pageSize; set => _pageSize = value; }
        public override IDocumentPaginatorSource Source => null!;

        // Pages are already counted. The base method asks for page int.MaxValue to force pagination.
        public override void ComputePageCount() { }

        public override DocumentPage GetPage(int pageNumber)
        {
            if (pageNumber < 0 || pageNumber >= _elements.Count) return DocumentPage.Missing;

            var el = _elements[pageNumber];
            el.Measure(_pageSize);
            el.Arrange(new Rect(_pageSize));
            el.UpdateLayout();
            return new DocumentPage(el, _pageSize, new Rect(_pageSize), new Rect(_pageSize));
        }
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
            Text = item.HidePrice ? string.Empty : item.PriceText,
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
