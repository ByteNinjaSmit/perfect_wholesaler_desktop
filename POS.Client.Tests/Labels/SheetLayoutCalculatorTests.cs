using POS.Client.Constants;
using POS.Client.Models.Labels;
using POS.Client.Services.Labels;
using Xunit;

namespace POS.Client.Tests.Labels;

public sealed class SheetLayoutCalculatorTests
{
    [Fact]
    public void BuiltIn48x20_YieldsExactly56LabelsPerA4Page()
    {
        var template = BuiltInLabelTemplates.Create48x20();
        var layout = SheetLayoutCalculator.Calculate(template);

        Assert.Equal(4, layout.Columns);
        Assert.Equal(14, layout.RowsPerPage);
        Assert.Equal(56, layout.LabelsPerPage);

        // A4 page dimensions
        double expectedPageW = LabelDesignerConstants.A4WidthMm * LabelDesignerConstants.MmToPx;
        double expectedPageH = LabelDesignerConstants.A4HeightMm * LabelDesignerConstants.MmToPx;
        Assert.Equal(expectedPageW, layout.PageWidthPx, precision: 2);
        Assert.Equal(expectedPageH, layout.PageHeightPx, precision: 2);

        // Side margin should be 6 mm: (210 - (4*48 + 3*2)) / 2 = 6 mm
        double expectedSideMarginPx = 6.0 * LabelDesignerConstants.MmToPx;
        Assert.Equal(expectedSideMarginPx, layout.LeftMarginPx, precision: 2);
        Assert.Equal(expectedSideMarginPx, layout.RightMarginPx, precision: 2);
    }

    [Fact]
    public void BuiltIn66x35_CalculatesCorrectGrid()
    {
        var template = BuiltInLabelTemplates.Create66x35();
        var layout = SheetLayoutCalculator.Calculate(template);

        Assert.Equal(3, layout.Columns);
        Assert.Equal(8, layout.RowsPerPage);
        Assert.Equal(24, layout.LabelsPerPage);
    }

    [Fact]
    public void BuiltIn50x30_CalculatesCorrectGrid()
    {
        var template = BuiltInLabelTemplates.Create50x30();
        var layout = SheetLayoutCalculator.Calculate(template);

        Assert.Equal(4, layout.Columns);
        Assert.Equal(9, layout.RowsPerPage);
        Assert.Equal(36, layout.LabelsPerPage);
    }

    [Fact]
    public void BuiltIn70x40_CalculatesCorrectGrid()
    {
        var template = BuiltInLabelTemplates.Create70x40();
        var layout = SheetLayoutCalculator.Calculate(template);

        Assert.Equal(2, layout.Columns);
        Assert.Equal(7, layout.RowsPerPage);
        Assert.Equal(14, layout.LabelsPerPage);
    }

    [Fact]
    public void RollMode_ProducesOneLabelPerPageWithExactDimensions()
    {
        var rollTemplate = new LabelTemplate
        {
            Name = "38x25 Roll",
            WidthMm = 38,
            HeightMm = 25,
            PaperKind = LabelPaperKind.Roll
        };

        var layout = SheetLayoutCalculator.Calculate(rollTemplate);

        Assert.Equal(1, layout.Columns);
        Assert.Equal(1, layout.RowsPerPage);
        Assert.Equal(1, layout.LabelsPerPage);

        double expectedWPx = 38 * LabelDesignerConstants.MmToPx;
        double expectedHPx = 25 * LabelDesignerConstants.MmToPx;
        Assert.Equal(expectedWPx, layout.PageWidthPx, precision: 2);
        Assert.Equal(expectedHPx, layout.PageHeightPx, precision: 2);
        Assert.Equal(0, layout.LeftMarginPx);
        Assert.Equal(0, layout.TopMarginPx);
        Assert.Equal(0, layout.ColumnGapPx);
        Assert.Equal(0, layout.RowGapPx);
    }

    [Fact]
    public void LandscapeA4_SwapsWidthAndHeight()
    {
        var template = BuiltInLabelTemplates.Create48x20();
        template.Orientation = LabelOrientation.Landscape;

        var layout = SheetLayoutCalculator.Calculate(template);

        double expectedPageW = LabelDesignerConstants.A4HeightMm * LabelDesignerConstants.MmToPx; // 297 mm
        double expectedPageH = LabelDesignerConstants.A4WidthMm * LabelDesignerConstants.MmToPx;  // 210 mm
        Assert.Equal(expectedPageW, layout.PageWidthPx, precision: 2);
        Assert.Equal(expectedPageH, layout.PageHeightPx, precision: 2);
    }
}
