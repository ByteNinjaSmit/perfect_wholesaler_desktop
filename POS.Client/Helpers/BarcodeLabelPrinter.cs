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

    public const string DefaultBusinessName = "PERFECT WHOLESALER";

    /// <summary>Supported label stocks, ordered to match legacy combo indexes.</summary>
    public static readonly IReadOnlyList<BarcodeLabelSize> LabelSizes = new[]
    {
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

        var doc = new FlowDocument
        {
            ColumnWidth = dlg.PrintableAreaWidth,
            PageWidth = dlg.PrintableAreaWidth,
            PageHeight = dlg.PrintableAreaHeight,
            PagePadding = new Thickness(0),
            FontFamily = new FontFamily("Segoe UI"),
            Foreground = Brushes.Black
        };

        var table = new Table { CellSpacing = 0 };
        for (int c = 0; c < size.Columns; c++)
            table.Columns.Add(new TableColumn { Width = new GridLength(labelWidth) });

        var rowGroup = new TableRowGroup();
        TableRow? currentRow = null;
        int printed = 0;

        foreach (var item in toPrint)
        {
            var barcode = GenerateBarcodeImage(item.Barcode);
            for (int q = 0; q < item.Quantity; q++)
            {
                if (printed % size.Columns == 0)
                {
                    currentRow = new TableRow();
                    rowGroup.Rows.Add(currentRow);
                }

                var sticker = CreateSticker(labelWidth, labelHeight, businessName, item, barcode);
                currentRow!.Cells.Add(new TableCell(new BlockUIContainer(sticker)) { Padding = new Thickness(0) });
                printed++;
            }
        }

        table.RowGroups.Add(rowGroup);
        doc.Blocks.Add(table);

        dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "Print Barcode Labels");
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
        var border = new Border
        {
            Width = width,
            Height = height,
            Padding = new Thickness(10, 5, 10, 5),
            Background = Brushes.White,
            BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(0.5)
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var businessText = new TextBlock
        {
            Text = businessName,
            FontWeight = FontWeights.Bold,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 2)
        };
        grid.Children.Add(businessText);
        Grid.SetRow(businessText, 0);

        if (barcode != null)
        {
            var img = new Image
            {
                Source = barcode,
                Stretch = Stretch.Uniform,
                MaxHeight = 26,            // short bars — leave room for larger text
                Margin = new Thickness(0, 2, 0, 2)
            };
            grid.Children.Add(img);
            Grid.SetRow(img, 1);
        }

        var bottomGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameText = new TextBlock
        {
            Text = item.Name,
            FontWeight = FontWeights.Bold,
            FontSize = 18,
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
            FontSize = 20,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };
        bottomGrid.Children.Add(priceText);
        Grid.SetColumn(priceText, 1);

        grid.Children.Add(bottomGrid);
        Grid.SetRow(bottomGrid, 2);

        border.Child = grid;
        return border;
    }
}
