using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Media;
using POS.Client.Models;
using ZXing;
using ZXing.Windows.Compatibility;
using System.Printing;

namespace POS.Client.Views.Products;

public partial class BarcodePrintWindow : Window
{
    private readonly Product _product;
    private int _qty = 1;

    public BarcodePrintWindow(Product product)
    {
        InitializeComponent();
        _product = product;
        LoadProductDetails();
    }

    private void LoadProductDetails()
    {
        TxtProductName.Text = _product.Name;
        TxtBarcode.Text = string.IsNullOrEmpty(_product.Barcode) ? "N/A" : _product.Barcode;
        TxtPreviewName.Text = _product.Name;
        
        decimal price = _product.RetailRate > 0 ? _product.RetailRate : _product.Mrp;
        TxtPreviewPrice.Text = price > 0 ? $"₹{price:0.00}" : "";

        if (!string.IsNullOrEmpty(_product.Barcode))
        {
            try
            {
                var writer = new BarcodeWriter
                {
                    Format = BarcodeFormat.CODE_128,
                    Options = new ZXing.Common.EncodingOptions
                    {
                        Height = 60,
                        Width = 240,
                        Margin = 0,
                        PureBarcode = true
                    }
                };
                var bitmap = writer.Write(_product.Barcode);
                using (var stream = new System.IO.MemoryStream())
                {
                    bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                    stream.Position = 0;
                    var bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.StreamSource = stream;
                    bitmapImage.EndInit();
                    ImgBarcode.Source = bitmapImage;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to generate barcode image: {ex.Message}");
            }
        }
    }

    private void BtnDec_Click(object sender, RoutedEventArgs e)
    {
        if (_qty > 1)
        {
            _qty--;
            TxtQty.Text = _qty.ToString();
        }
    }

    private void BtnInc_Click(object sender, RoutedEventArgs e)
    {
        _qty++;
        TxtQty.Text = _qty.ToString();
    }

    private void TxtQty_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (TxtTotalLabels == null) return; // Prevent issue during initialization
        
        if (int.TryParse(TxtQty.Text, out int parsedQty) && parsedQty > 0)
        {
            _qty = parsedQty;
            TxtTotalLabels.Text = $"Total Labels: {_qty}";
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        if (_qty <= 0) return;

        var dlg = new PrintDialog();
        if (dlg.ShowDialog() == true)
        {
            int cols = 3;
            double labelWidth = 66 * 3.7795275591; // 1 mm = 3.7795275591 WPF pixels (96 DPI)
            double labelHeight = 35 * 3.7795275591;

            if (CmbLabelSize.SelectedIndex == 1) // 50x30 mm
            {
                cols = 4;
                labelWidth = 50 * 3.7795275591;
                labelHeight = 30 * 3.7795275591;
            }
            else if (CmbLabelSize.SelectedIndex == 2) // 70x40 mm
            {
                cols = 2;
                labelWidth = 70 * 3.7795275591;
                labelHeight = 40 * 3.7795275591;
            }

            FlowDocument doc = new FlowDocument
            {
                ColumnWidth = dlg.PrintableAreaWidth,
                PageWidth = dlg.PrintableAreaWidth,
                PageHeight = dlg.PrintableAreaHeight,
                PagePadding = new Thickness(0),
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = Brushes.Black
            };

            Table table = new Table { CellSpacing = 0 };
            for (int i = 0; i < cols; i++)
            {
                table.Columns.Add(new TableColumn { Width = new GridLength(labelWidth) });
            }

            TableRowGroup rowGroup = new TableRowGroup();
            TableRow? currentRow = null;

            for (int i = 0; i < _qty; i++)
            {
                if (i % cols == 0)
                {
                    currentRow = new TableRow();
                    rowGroup.Rows.Add(currentRow);
                }

                var cellContainer = CreateStickerVisual(labelWidth, labelHeight);
                currentRow?.Cells.Add(new TableCell(new BlockUIContainer(cellContainer)) { Padding = new Thickness(0) });
            }

            table.RowGroups.Add(rowGroup);
            doc.Blocks.Add(table);

            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "Print Barcode Labels");
            Close();
        }
    }

    private UIElement CreateStickerVisual(double width, double height)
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
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Business Name
        grid.Children.Add(new TextBlock
        {
            Text = "PERFECT WHOLESALER",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 2)
        });
        Grid.SetRow((UIElement)grid.Children[0], 0);

        // Barcode Image
        if (ImgBarcode.Source != null)
        {
            var img = new Image
            {
                Source = ImgBarcode.Source,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 2, 0, 2)
            };
            grid.Children.Add(img);
            Grid.SetRow(img, 1);
        }

        // Product Info
        var bottomGrid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameText = new TextBlock
        {
            Text = _product.Name,
            FontWeight = FontWeights.Bold,
            FontSize = 14,
            MaxWidth = width * 0.7,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        bottomGrid.Children.Add(nameText);
        Grid.SetColumn(nameText, 0);

        var priceText = new TextBlock
        {
            Text = TxtPreviewPrice.Text,
            FontWeight = FontWeights.Bold,
            FontSize = 15,
            Margin = new Thickness(5, 0, 0, 0)
        };
        bottomGrid.Children.Add(priceText);
        Grid.SetColumn(priceText, 1);

        grid.Children.Add(bottomGrid);
        Grid.SetRow(bottomGrid, 2);

        border.Child = grid;
        return border;
    }
}
