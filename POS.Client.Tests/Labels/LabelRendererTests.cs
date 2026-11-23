using System.Threading;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelRendererTests
{
    private static void RunInSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    [Fact]
    public void Build_RendersBorderAndCanvasWithExactDimensions()
    {
        RunInSta(() =>
        {
            var template = BuiltInLabelTemplates.Create48x20();
            var item = new BarcodeLabelItem
            {
                Name = "Test Product",
                Barcode = "8901030383456",
                PriceText = "₹150.00",
                RetailRate = 150m,
                Quantity = 1
            };

            var visual = LabelRenderer.Build(template, item, "Test Wholesaler", "Main Store");
            Assert.IsType<Border>(visual);

            var border = (Border)visual;
            double expectedW = template.WidthMm * LabelDesignerConstants.MmToPx;
            double expectedH = template.HeightMm * LabelDesignerConstants.MmToPx;

            Assert.Equal(expectedW, border.Width, precision: 2);
            Assert.Equal(expectedH, border.Height, precision: 2);

            var canvas = Assert.IsType<Canvas>(border.Child);
            Assert.NotEmpty(canvas.Children);

            // Every child element should have its Tag pointing to the source LabelElement
            foreach (UIElement child in canvas.Children)
            {
                var fe = Assert.IsAssignableFrom<FrameworkElement>(child);
                Assert.IsType<LabelElement>(fe.Tag);
            }
        });
    }

    [Fact]
    public void EmptyBarcode_RendersNoBarcodeElement_WithoutException()
    {
        RunInSta(() =>
        {
            var template = BuiltInLabelTemplates.Create48x20();
            var item = new BarcodeLabelItem
            {
                Name = "Product Without Barcode",
                Barcode = "",
                PriceText = "₹50.00",
                Quantity = 1
            };

            var visual = LabelRenderer.Build(template, item);
            var border = (Border)visual;
            var canvas = (Canvas)border.Child;

            // In print mode (isDesignerPreview = false), no element rendered for empty barcode
            foreach (UIElement child in canvas.Children)
            {
                var fe = (FrameworkElement)child;
                var el = (LabelElement)fe.Tag;
                Assert.NotEqual(LabelElementKind.Barcode, el.Kind);
            }
        });
    }

    [Fact]
    public void Ean13WithFiveDigits_FallsBackGracefully_NoCrash()
    {
        RunInSta(() =>
        {
            var template = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
            var barcodeEl = template.Elements.First(e => e.Kind == LabelElementKind.Barcode);
            barcodeEl.BarcodeFormat = BarcodeSymbology.Ean13;

            var item = new BarcodeLabelItem
            {
                Name = "Fallback Product",
                Barcode = "12345", // 5 digits is invalid for EAN-13
                PriceText = "₹99.00",
                Quantity = 1
            };

            var visual = LabelRenderer.Build(template, item);
            var border = (Border)visual;
            var canvas = (Canvas)border.Child;

            // Successfully rendered via Code128 fallback without throwing
            Assert.NotEmpty(canvas.Children);
        });
    }

    [Fact]
    public void LongProductName_AndUnicodeMarathi_RendersCorrectly()
    {
        RunInSta(() =>
        {
            var template = BuiltInLabelTemplates.Create48x20();
            var item = new BarcodeLabelItem
            {
                Name = "फार लांब नाव असलेले उत्पादन - बासमती तांदूळ प्रीमियम क्वालिटी ५ किलो पॅक",
                Barcode = "8901234567890",
                PriceText = "₹450.00",
                Quantity = 1
            };

            var visual = LabelRenderer.Build(template, item);
            var border = (Border)visual;
            var canvas = (Canvas)border.Child;

            var nameVisual = canvas.Children.OfType<TextBlock>()
                .FirstOrDefault(tb => tb.Tag is LabelElement le && le.Kind == LabelElementKind.ProductName);

            Assert.NotNull(nameVisual);
            Assert.Equal(item.Name, nameVisual.Text);
        });
    }

    [Fact]
    public void EmptyOptionalFields_RenderNothing()
    {
        RunInSta(() =>
        {
            var template = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
            // Add optional elements with empty values
            template.Elements.Add(new LabelElement { Kind = LabelElementKind.WholesaleRate, Visible = true, WidthMm = 20, HeightMm = 5 });
            template.Elements.Add(new LabelElement { Kind = LabelElementKind.HsnCode, Visible = true, WidthMm = 20, HeightMm = 5 });

            var item = new BarcodeLabelItem
            {
                Name = "Basic Item",
                Barcode = "123456",
                PriceText = "₹10.00",
                WholesaleRate = null,
                HsnCode = null
            };

            var visual = LabelRenderer.Build(template, item);
            var border = (Border)visual;
            var canvas = (Canvas)border.Child;

            var kinds = canvas.Children.OfType<FrameworkElement>()
                .Select(fe => ((LabelElement)fe.Tag).Kind)
                .ToList();

            Assert.DoesNotContain(LabelElementKind.WholesaleRate, kinds);
            Assert.DoesNotContain(LabelElementKind.HsnCode, kinds);
        });
    }
}
