using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class LabelTemplateValidatorTests
{
    [Fact]
    public void BuiltInTemplates_PassValidationWithoutErrors()
    {
        foreach (var t in BuiltInLabelTemplates.All)
        {
            var res = LabelTemplateValidator.Validate(t);
            Assert.True(res.IsValid, $"Template {t.Name} failed validation: {string.Join(", ", res.Errors)}");
            Assert.Empty(res.Errors);
        }
    }

    [Fact]
    public void EmptyName_FailsValidation()
    {
        var t = BuiltInLabelTemplates.Create48x20();
        t.Name = "   ";
        var res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("Template name cannot be empty"));
    }

    [Fact]
    public void DimensionsOutOfBounds_FailsValidation()
    {
        var t = BuiltInLabelTemplates.Create48x20();
        t.WidthMm = 5; // below 15 mm
        var res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("Label width must be between"));

        t = BuiltInLabelTemplates.Create48x20();
        t.HeightMm = 500; // above 297 mm
        res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("Label height must be between"));
    }

    [Fact]
    public void NegativeGaps_FailsValidation()
    {
        var t = BuiltInLabelTemplates.Create48x20();
        t.ColumnGapMm = -1;
        var res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("Column gap cannot be negative"));

        t = BuiltInLabelTemplates.Create48x20();
        t.RowGapMm = -0.5;
        res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("Row gap cannot be negative"));
    }

    [Fact]
    public void LabelWiderThanSheet_FailsValidation()
    {
        var t = BuiltInLabelTemplates.Create48x20();
        t.WidthMm = 60; // 4 * 60 + 3 * 2 = 246 mm > 210 mm
        t.Columns = 4;
        var res = LabelTemplateValidator.Validate(t);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("exceeds A4 sheet width"));
    }

    [Fact]
    public void ElementOutsideBounds_ProducesWarningNotError()
    {
        var t = BuiltInLabelTemplates.Create48x20();
        t.Elements.Add(new LabelElement
        {
            Kind = LabelElementKind.CustomText,
            XMm = 45,
            YMm = 18,
            WidthMm = 10, // 45 + 10 = 55 mm > 48 mm width
            HeightMm = 5
        });

        var res = LabelTemplateValidator.Validate(t);
        Assert.True(res.IsValid); // warned, not blocked
        Assert.Contains(res.Warnings, w => w.Contains("extends beyond label boundary"));
    }

    [Fact]
    public void ValidateBarcode_Ean13WithFiveDigits_FallsBackToCode128WithWarning()
    {
        var (isValid, warning, resolved) = LabelTemplateValidator.ValidateBarcode("12345", BarcodeSymbology.Ean13);
        Assert.False(isValid);
        Assert.NotNull(warning);
        Assert.Contains("EAN-13 requires 12 or 13 digits", warning);
        Assert.Equal(BarcodeSymbology.Code128, resolved);
    }

    [Fact]
    public void ValidateBarcode_Ean13With13Digits_IsValid()
    {
        var (isValid, warning, resolved) = LabelTemplateValidator.ValidateBarcode("8901030383456", BarcodeSymbology.Ean13);
        Assert.True(isValid);
        Assert.Null(warning);
        Assert.Equal(BarcodeSymbology.Ean13, resolved);
    }

    [Fact]
    public void ValidateBarcode_EmptyOrWhitespace_IsValid()
    {
        var (isValid, warning, resolved) = LabelTemplateValidator.ValidateBarcode("", BarcodeSymbology.Ean13);
        Assert.True(isValid);
        Assert.Null(warning);

        (isValid, warning, resolved) = LabelTemplateValidator.ValidateBarcode(null, BarcodeSymbology.Code128);
        Assert.True(isValid);
        Assert.Null(warning);
    }

    [Fact]
    public void ValidateBarcode_Code39InvalidChars_FallsBackToCode128()
    {
        var (isValid, warning, resolved) = LabelTemplateValidator.ValidateBarcode("bad@char#", BarcodeSymbology.Code39);
        Assert.False(isValid);
        Assert.NotNull(warning);
        Assert.Equal(BarcodeSymbology.Code128, resolved);
    }
}
