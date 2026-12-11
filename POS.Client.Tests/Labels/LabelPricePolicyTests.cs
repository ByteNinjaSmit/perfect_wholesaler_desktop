using System.Threading;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Models.Labels;
using POS.Client.Tests.Help;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelPricePolicyTests
{
    private static void RunInSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    private static Dictionary<LabelElementKind, string> RenderText(LabelTemplate template, BarcodeLabelItem item)
    {
        var canvas = (Canvas)((Border)LabelRenderer.Build(template, item)).Child;
        return canvas.Children.OfType<TextBlock>().ToDictionary(t => ((LabelElement)t.Tag).Kind, t => t.Text);
    }

    private static LabelTemplate TemplateWithAllPrices()
    {
        var template = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
        template.Elements.Add(new LabelElement { Kind = LabelElementKind.Mrp, Visible = true, WidthMm = 20, HeightMm = 5 });
        template.Elements.Add(new LabelElement { Kind = LabelElementKind.WholesaleRate, Visible = true, WidthMm = 20, HeightMm = 5 });
        return template;
    }

    private static Product Priced(decimal retail) => new()
    {
        Id = "p", Name = "Item", Barcode = "12345678",
        RetailRate = retail, Mrp = 500m, WholesaleRate = 300m
    };

    [Fact]
    public void WholesaleRate_IsNeverRendered()
    {
        RunInSta(() =>
        {
            var texts = RenderText(TemplateWithAllPrices(), BarcodeLabelItem.FromProduct(Priced(350m)));

            Assert.False(texts.ContainsKey(LabelElementKind.WholesaleRate));
            Assert.True(texts.ContainsKey(LabelElementKind.RetailRate));
        });
    }

    [Fact]
    public void HidePrice_BlanksRetailAndMrp()
    {
        RunInSta(() =>
        {
            var item = BarcodeLabelItem.FromProduct(Priced(350m), 1, hidePrice: true);
            var texts = RenderText(TemplateWithAllPrices(), item);

            Assert.False(texts.ContainsKey(LabelElementKind.RetailRate));
            Assert.False(texts.ContainsKey(LabelElementKind.Mrp));
            Assert.True(texts.ContainsKey(LabelElementKind.ProductName));
        });
    }

    [Fact]
    public void MissingRetailRate_NeverFallsBackToAnotherRate()
    {
        RunInSta(() =>
        {
            var product = Priced(0m);
            var texts = RenderText(BuiltInLabelTemplates.Create48x20(), BarcodeLabelItem.FromProduct(product));
            var row = new BarcodeRowItem(product);

            Assert.False(texts.ContainsKey(LabelElementKind.RetailRate));
            Assert.Equal(string.Empty, row.PriceText);
            Assert.Equal(LabelPricePolicy.RetailMissingHint, row.RateDisplay);
            Assert.Null(row.ToLabelItem().RetailRate);
        });
    }

    [Fact]
    public void StoreUser_OrUnknownUser_CannotHidePrice()
    {
        Assert.False(LabelPricePolicy.EffectiveHide(true, new FakePermissions(isSuperAdmin: false)));
        Assert.False(LabelPricePolicy.EffectiveHide(true, null));
        Assert.True(LabelPricePolicy.EffectiveHide(true, new FakePermissions(isSuperAdmin: true)));
    }

    [Fact]
    public void StoreUser_OnlyGetsTemplatesThatShowTheRetailRate()
    {
        var withRetail = BuiltInLabelTemplates.Create48x20();
        var removed = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
        removed.Elements.RemoveAll(e => e.Kind == LabelElementKind.RetailRate);
        var offLabel = BuiltInLabelTemplates.Create48x20().Clone(asNewCustom: true);
        offLabel.Elements.First(e => e.Kind == LabelElementKind.RetailRate).XMm = offLabel.WidthMm + 5;
        var all = new[] { withRetail, removed, offLabel };

        Assert.Equal(new[] { withRetail }, LabelPricePolicy.AllowedTemplates(all, new FakePermissions()));
        Assert.Equal(3, LabelPricePolicy.AllowedTemplates(all, new FakePermissions(isSuperAdmin: true)).Count);
    }
}
