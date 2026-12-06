using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Export;
using POS.Client.Services.Labels;

namespace POS.Client.Helpers;

/// <summary>
/// Single shared label renderer used by BOTH the live preview and the print engine,
/// ensuring 100% WYSIWYG fidelity. Millimetre positions are translated to WPF DIPs on a Canvas.
/// </summary>
public static class LabelRenderer
{
    public static FrameworkElement Build(
        LabelTemplate template,
        BarcodeLabelItem item,
        string? businessName = null,
        string? storeName = null,
        bool isDesignerPreview = false)
    {
        double mmToPx = LabelDesignerConstants.MmToPx;
        double widthPx = Math.Max(1.0, template.WidthMm * mmToPx);
        double heightPx = Math.Max(1.0, template.HeightMm * mmToPx);

        var border = new Border
        {
            Width = widthPx,
            Height = heightPx,
            Background = Brushes.White,
            BorderBrush = template.BorderStyle == LabelBorderStyle.Hairline ? Brushes.LightGray : Brushes.Transparent,
            BorderThickness = template.BorderStyle == LabelBorderStyle.Hairline ? new Thickness(0.5) : new Thickness(0),
            ClipToBounds = true,
            SnapsToDevicePixels = true
        };

        var canvas = new Canvas
        {
            Width = widthPx,
            Height = heightPx,
            ClipToBounds = true
        };
        border.Child = canvas;

        var resolvedBusiness = !string.IsNullOrWhiteSpace(businessName)
            ? businessName
            : BarcodeLabelPrinter.DefaultBusinessName;

        var resolvedStore = !string.IsNullOrWhiteSpace(storeName)
            ? storeName
            : resolvedBusiness;

        if (template.Elements == null) return border;

        foreach (var element in template.Elements)
        {
            if (!element.Visible) continue;

            double elLeft = element.XMm * mmToPx;
            double elTop = element.YMm * mmToPx;
            double elWidth = Math.Max(1.0, element.WidthMm * mmToPx);
            double elHeight = Math.Max(1.0, element.HeightMm * mmToPx);

            FrameworkElement? visual = null;

            if (element.Kind == LabelElementKind.Barcode)
            {
                visual = RenderBarcodeElement(element, item.Barcode, elWidth, elHeight, isDesignerPreview);
            }
            else
            {
                string? textValue = ResolveElementText(element.Kind, item, resolvedBusiness, resolvedStore, element.CustomText);
                if (string.IsNullOrWhiteSpace(textValue))
                {
                    // Empty values render nothing
                    continue;
                }

                visual = RenderTextElement(element, textValue, elWidth, elHeight);
            }

            if (visual != null)
            {
                visual.Tag = element;
                Canvas.SetLeft(visual, elLeft);
                Canvas.SetTop(visual, elTop);
                canvas.Children.Add(visual);
            }
        }

        return border;
    }

    private static FrameworkElement? RenderBarcodeElement(
        LabelElement element,
        string? barcodeCode,
        double widthPx,
        double heightPx,
        bool isDesignerPreview)
    {
        string code = barcodeCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
        {
            if (isDesignerPreview)
            {
                // In designer preview with empty barcode, show a faint placeholder box
                return new Border
                {
                    Width = widthPx,
                    Height = heightPx,
                    BorderBrush = Brushes.Silver,
                    BorderThickness = new Thickness(1),
                    Background = new SolidColorBrush(Color.FromArgb(20, 0, 0, 0)),
                    Child = new TextBlock
                    {
                        Text = "No Barcode",
                        FontSize = 9,
                        Foreground = Brushes.Gray,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
            }
            return null;
        }

        var (isValid, warning, resolvedSymbology) = LabelTemplateValidator.ValidateBarcode(code, element.BarcodeFormat);
        BitmapSource? bitmap = BarcodeLabelPrinter.GenerateBarcodeImage(
            code,
            resolvedSymbology,
            width: (int)Math.Max(100, Math.Round(widthPx * 2)),
            height: (int)Math.Max(30, Math.Round(heightPx * 2)),
            pureBarcode: !element.ShowBarcodeText);

        if (bitmap == null) return null;

        var image = new Image
        {
            Source = bitmap,
            Stretch = Stretch.Fill,
            Width = widthPx,
            Height = heightPx,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (element.ShowBarcodeText)
        {
            // Barcode with human-readable text stacked underneath
            var stack = new StackPanel
            {
                Width = widthPx,
                Height = heightPx,
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            double imgHeight = Math.Max(4, heightPx - (element.FontSizePt * 96.0 / 72.0 + 2));
            image.Height = imgHeight;
            stack.Children.Add(image);

            var textBlock = new TextBlock
            {
                Text = code,
                FontSize = element.FontSizePt * 96.0 / 72.0,
                FontFamily = new FontFamily(LabelDesignerConstants.DefaultFontFamily),
                FontWeight = element.Bold ? FontWeights.Bold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            };
            stack.Children.Add(textBlock);
            return stack;
        }

        return image;
    }

    private static FrameworkElement RenderTextElement(
        LabelElement element,
        string rawText,
        double widthPx,
        double heightPx)
    {
        string displayText = rawText;
        if (!string.IsNullOrWhiteSpace(element.Prefix))
        {
            string pfx = element.Prefix;
            displayText = (pfx.EndsWith(" ") || pfx.EndsWith("₹"))
                ? pfx + rawText
                : pfx + " " + rawText;
        }

        double ptToPx = 96.0 / 72.0;
        double targetFontSize = Math.Max(4.0, element.FontSizePt * ptToPx);

        var tb = new TextBlock
        {
            Text = displayText,
            FontFamily = new FontFamily(LabelDesignerConstants.DefaultFontFamily),
            FontWeight = element.Bold ? FontWeights.Bold : FontWeights.Normal,
            FontSize = targetFontSize,
            Foreground = Brushes.Black,
            Width = widthPx,
            Height = heightPx,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = element.MaxLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextAlignment = element.Align switch
            {
                LabelAlignment.Center => TextAlignment.Center,
                LabelAlignment.Right => TextAlignment.Right,
                _ => TextAlignment.Left
            }
        };

        if (element.AutoShrink && !string.IsNullOrWhiteSpace(displayText))
        {
            double minFontSize = 4.5 * ptToPx;
            double currentSize = targetFontSize;
            var culture = CultureInfo.CurrentCulture;
            var typeface = new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch);

            while (currentSize > minFontSize)
            {
                var ft = new FormattedText(
                    displayText,
                    culture,
                    FlowDirection.LeftToRight,
                    typeface,
                    currentSize,
                    Brushes.Black,
                    1.0)
                {
                    MaxTextWidth = Math.Max(1.0, widthPx)
                };

                if (element.MaxLines == 1)
                {
                    if (ft.Width <= widthPx + 0.5 && ft.Height <= heightPx + 0.5)
                        break;
                }
                else
                {
                    if (ft.Height <= heightPx + 0.5)
                        break;
                }
                currentSize -= 0.5;
            }
            tb.FontSize = Math.Max(minFontSize, currentSize);
        }

        return tb;
    }

    private static string? ResolveElementText(
        LabelElementKind kind,
        BarcodeLabelItem item,
        string businessName,
        string storeName,
        string? customText)
    {
        return kind switch
        {
            LabelElementKind.BusinessName => businessName,
            LabelElementKind.StoreName => storeName,
            LabelElementKind.ProductName => item.Name,
            LabelElementKind.BarcodeText => item.Barcode,
            LabelElementKind.Mrp => item.Mrp.HasValue && item.Mrp.Value > 0
                ? ExportFormatting.FormatInr(item.Mrp.Value)
                : string.Empty,
            LabelElementKind.RetailRate => item.RetailRate.HasValue && item.RetailRate.Value > 0
                ? ExportFormatting.FormatInr(item.RetailRate.Value)
                : (!string.IsNullOrWhiteSpace(item.PriceText) ? item.PriceText : string.Empty),
            LabelElementKind.WholesaleRate => item.WholesaleRate.HasValue && item.WholesaleRate.Value > 0
                ? ExportFormatting.FormatInr(item.WholesaleRate.Value)
                : string.Empty,
            LabelElementKind.Unit => item.Unit ?? string.Empty,
            LabelElementKind.HsnCode => item.HsnCode ?? string.Empty,
            LabelElementKind.GstPercent => item.GstPercent.HasValue && item.GstPercent.Value > 0
                ? $"{item.GstPercent.Value:0.##}%"
                : string.Empty,
            LabelElementKind.Sku => item.Sku ?? string.Empty,
            LabelElementKind.CustomText => customText ?? string.Empty,
            LabelElementKind.PackedDate => item.PackedDate.HasValue
                ? ExportFormatting.FormatDate(item.PackedDate.Value)
                : (!string.IsNullOrWhiteSpace(customText) ? customText : POS.Client.Helpers.IstDateTime.Today.ToString("dd-MM-yyyy")),
            _ => string.Empty
        };
    }
}
