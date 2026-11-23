using POS.Client.Models.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelTemplateTests
{
    [Fact]
    public void BuiltInTemplates_ContainsExactlyFourStockSizes()
    {
        var all = BuiltInLabelTemplates.All;
        Assert.Equal(4, all.Count);

        var t1 = all[0];
        Assert.Equal("48 × 20 mm (4 cols)", t1.Name);
        Assert.Equal(48, t1.WidthMm);
        Assert.Equal(20, t1.HeightMm);
        Assert.Equal(4, t1.Columns);
        Assert.True(t1.IsBuiltIn);
        Assert.True(t1.IsDefault);

        var t2 = all[1];
        Assert.Equal("66 × 35 mm (3 cols)", t2.Name);
        Assert.Equal(66, t2.WidthMm);
        Assert.Equal(35, t2.HeightMm);
        Assert.Equal(3, t2.Columns);
        Assert.True(t2.IsBuiltIn);

        var t3 = all[2];
        Assert.Equal("50 × 30 mm (4 cols)", t3.Name);
        Assert.Equal(50, t3.WidthMm);
        Assert.Equal(30, t3.HeightMm);
        Assert.Equal(4, t3.Columns);
        Assert.True(t3.IsBuiltIn);

        var t4 = all[3];
        Assert.Equal("70 × 40 mm (2 cols)", t4.Name);
        Assert.Equal(70, t4.WidthMm);
        Assert.Equal(40, t4.HeightMm);
        Assert.Equal(2, t4.Columns);
        Assert.True(t4.IsBuiltIn);
    }

    [Fact]
    public void BuiltInTemplates_HaveRequiredElements()
    {
        foreach (var t in BuiltInLabelTemplates.All)
        {
            Assert.Contains(t.Elements, e => e.Kind == LabelElementKind.BusinessName);
            Assert.Contains(t.Elements, e => e.Kind == LabelElementKind.Barcode);
            Assert.Contains(t.Elements, e => e.Kind == LabelElementKind.ProductName);
            Assert.Contains(t.Elements, e => e.Kind == LabelElementKind.RetailRate);
        }
    }

    [Fact]
    public void LabelElementKind_NeverExposesCostOrPurchaseFields()
    {
        var names = Enum.GetNames<LabelElementKind>();
        foreach (var name in names)
        {
            Assert.DoesNotContain("Purchase", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Cost", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Clone_CreatesIndependentDeepCopy()
    {
        var original = BuiltInLabelTemplates.Create48x20();
        var copy = original.Clone(asNewCustom: true);

        Assert.NotEqual(original.Id, copy.Id);
        Assert.False(copy.IsBuiltIn);
        Assert.False(copy.IsDefault);
        Assert.Contains("(Copy)", copy.Name);
        Assert.Equal(original.Elements.Count, copy.Elements.Count);

        // Mutating copy elements should not mutate original
        copy.Elements[0].XMm = 999;
        Assert.NotEqual(999, original.Elements[0].XMm);
    }
}
