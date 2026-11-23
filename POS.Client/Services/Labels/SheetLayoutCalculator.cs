using POS.Client.Constants;
using POS.Client.Models.Labels;

namespace POS.Client.Services.Labels;

public sealed record SheetLayout(
    int Columns,
    int RowsPerPage,
    int LabelsPerPage,
    double LabelWidthPx,
    double LabelHeightPx,
    double ColumnGapPx,
    double RowGapPx,
    double LeftMarginPx,
    double TopMarginPx,
    double RightMarginPx,
    double BottomMarginPx,
    double PageWidthPx,
    double PageHeightPx);

/// <summary>
/// Computes physical sheet layout (columns, rows per page, centring margins, gaps)
/// for standard sheets (A4) and continuous thermal roll printing.
/// Pure, deterministic, and unit-tested.
/// </summary>
public static class SheetLayoutCalculator
{
    public static SheetLayout Calculate(LabelTemplate template)
    {
        double mmToPx = LabelDesignerConstants.MmToPx;

        if (template.PaperKind == LabelPaperKind.Roll)
        {
            // Continuous roll: one label per page, exact label dimensions, zero margins/gaps
            double wPx = template.WidthMm * mmToPx;
            double hPx = template.HeightMm * mmToPx;
            return new SheetLayout(
                Columns: 1,
                RowsPerPage: 1,
                LabelsPerPage: 1,
                LabelWidthPx: wPx,
                LabelHeightPx: hPx,
                ColumnGapPx: 0,
                RowGapPx: 0,
                LeftMarginPx: 0,
                TopMarginPx: 0,
                RightMarginPx: 0,
                BottomMarginPx: 0,
                PageWidthPx: wPx,
                PageHeightPx: hPx);
        }

        // Standard sheet (A4)
        double pageWidthMm = template.Orientation == LabelOrientation.Landscape
            ? LabelDesignerConstants.A4HeightMm
            : LabelDesignerConstants.A4WidthMm;
        double pageHeightMm = template.Orientation == LabelOrientation.Landscape
            ? LabelDesignerConstants.A4WidthMm
            : LabelDesignerConstants.A4HeightMm;

        double pageWidthPx = pageWidthMm * mmToPx;
        double pageHeightPx = pageHeightMm * mmToPx;

        double labelWidthPx = template.WidthMm * mmToPx;
        double labelHeightPx = template.HeightMm * mmToPx;
        double columnGapPx = template.ColumnGapMm * mmToPx;
        double rowGapPx = template.RowGapMm * mmToPx;

        int columns = Math.Max(1, template.Columns);

        // Derive horizontal centering margin if explicit side margins are zero
        double gridWidthPx = (columns * labelWidthPx) + ((columns - 1) * columnGapPx);
        double leftMarginPx, rightMarginPx;

        var margins = template.PageMarginsMm ?? new LabelPageMargins();
        if (margins.Left > 0 || margins.Right > 0)
        {
            leftMarginPx = margins.Left * mmToPx;
            rightMarginPx = margins.Right * mmToPx;
        }
        else
        {
            double sideMargin = Math.Max(0, (pageWidthPx - gridWidthPx) / 2.0);
            leftMarginPx = sideMargin;
            rightMarginPx = sideMargin;
        }

        double topMarginPx = margins.Top * mmToPx;
        double bottomMarginPx = margins.Bottom * mmToPx;

        int rows;
        if (template.Rows > 0)
        {
            rows = template.Rows;
        }
        else
        {
            double availableHeightPx = pageHeightPx - topMarginPx - bottomMarginPx;
            rows = Math.Max(1, (int)Math.Floor((availableHeightPx + rowGapPx) / (labelHeightPx + rowGapPx)));
        }

        int labelsPerPage = columns * rows;

        return new SheetLayout(
            Columns: columns,
            RowsPerPage: rows,
            LabelsPerPage: labelsPerPage,
            LabelWidthPx: labelWidthPx,
            LabelHeightPx: labelHeightPx,
            ColumnGapPx: columnGapPx,
            RowGapPx: rowGapPx,
            LeftMarginPx: leftMarginPx,
            TopMarginPx: topMarginPx,
            RightMarginPx: rightMarginPx,
            BottomMarginPx: bottomMarginPx,
            PageWidthPx: pageWidthPx,
            PageHeightPx: pageHeightPx);
    }
}
