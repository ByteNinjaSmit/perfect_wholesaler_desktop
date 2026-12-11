using POS.Client.Constants;
using POS.Client.Models.Labels;

namespace POS.Client.Services.Labels;

public sealed record LabelValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public static LabelValidationResult Success(IReadOnlyList<string>? warnings = null)
        => new(true, Array.Empty<string>(), warnings ?? Array.Empty<string>());

    public static LabelValidationResult Failure(IReadOnlyList<string> errors, IReadOnlyList<string>? warnings = null)
        => new(false, errors, warnings ?? Array.Empty<string>());
}

/// <summary>
/// Pure validation logic for label templates, physical dimensions, sheet layout, and barcode symbologies.
/// Unit-tested and free of UI dependencies.
/// </summary>
public static class LabelTemplateValidator
{
    public static LabelValidationResult Validate(LabelTemplate template)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (string.IsNullOrWhiteSpace(template.Name))
        {
            errors.Add("Template name cannot be empty.");
        }

        if (template.WidthMm < LabelDesignerConstants.MinLabelWidthMm || template.WidthMm > LabelDesignerConstants.MaxLabelWidthMm)
        {
            errors.Add($"Label width must be between {LabelDesignerConstants.MinLabelWidthMm} and {LabelDesignerConstants.MaxLabelWidthMm} mm.");
        }

        if (template.HeightMm < LabelDesignerConstants.MinLabelHeightMm || template.HeightMm > LabelDesignerConstants.MaxLabelHeightMm)
        {
            errors.Add($"Label height must be between {LabelDesignerConstants.MinLabelHeightMm} and {LabelDesignerConstants.MaxLabelHeightMm} mm.");
        }

        if (template.Columns < LabelDesignerConstants.MinColumns || template.Columns > LabelDesignerConstants.MaxColumns)
        {
            errors.Add($"Columns must be between {LabelDesignerConstants.MinColumns} and {LabelDesignerConstants.MaxColumns}.");
        }

        if (template.ColumnGapMm < 0)
        {
            errors.Add("Column gap cannot be negative.");
        }

        if (template.RowGapMm < 0)
        {
            errors.Add("Row gap cannot be negative.");
        }

        if (template.PageMarginsMm == null)
        {
            errors.Add("Page margins are required.");
        }
        else
        {
            if (template.PageMarginsMm.Top < 0 || template.PageMarginsMm.Bottom < 0 ||
                template.PageMarginsMm.Left < 0 || template.PageMarginsMm.Right < 0)
            {
                errors.Add("Page margins cannot be negative.");
            }
        }

        // Sheet fit check for A4
        if (template.PaperKind == LabelPaperKind.A4)
        {
            double left = template.PageMarginsMm?.Left ?? 0;
            double right = template.PageMarginsMm?.Right ?? 0;
            double top = template.PageMarginsMm?.Top ?? 0;
            double bottom = template.PageMarginsMm?.Bottom ?? 0;

            double requiredWidth = (template.Columns * template.WidthMm) +
                                   ((template.Columns - 1) * template.ColumnGapMm) +
                                   left + right;

            if (requiredWidth > LabelDesignerConstants.A4WidthMm)
            {
                errors.Add($"Total width ({requiredWidth:F1} mm) exceeds A4 sheet width ({LabelDesignerConstants.A4WidthMm} mm). Reduce label width, columns, gaps, or margins.");
            }

            if (template.Rows > 0)
            {
                double requiredHeight = (template.Rows * template.HeightMm) +
                                        ((template.Rows - 1) * template.RowGapMm) +
                                        top + bottom;
                if (requiredHeight > LabelDesignerConstants.A4HeightMm)
                {
                    errors.Add($"Total height ({requiredHeight:F1} mm) exceeds A4 sheet height ({LabelDesignerConstants.A4HeightMm} mm). Reduce label height, rows, gaps, or margins.");
                }
            }
        }

        // Element warnings (warn, do not block)
        if (template.Elements != null)
        {
            foreach (var el in template.Elements)
            {
                if (!el.Visible) continue;

                if (el.XMm < 0 || el.YMm < 0 ||
                    (el.XMm + el.WidthMm) > template.WidthMm + 0.1 ||
                    (el.YMm + el.HeightMm) > template.HeightMm + 0.1)
                {
                    warnings.Add($"Element '{el.Kind}' extends beyond label boundary.");
                }

                if (el.Kind == LabelElementKind.WholesaleRate)
                {
                    warnings.Add("Wholesale Rate is never printed on labels; remove this field.");
                }

                if (el.Kind == LabelElementKind.Barcode)
                {
                    if (el.WidthMm < 20.0)
                    {
                        warnings.Add("Barcode element width is under 20 mm; small barcodes may be difficult for scanners to read.");
                    }
                    if (el.HeightMm < 4.0)
                    {
                        warnings.Add("Barcode height is under 4 mm; minimum recommended bar height is 5 mm.");
                    }
                }
            }
        }

        return new LabelValidationResult(errors.Count == 0, errors, warnings);
    }

    /// <summary>
    /// Validates a barcode string against the requested symbology.
    /// Returns whether it is valid, a warning if falling back, and the resolved symbology to use.
    /// </summary>
    public static (bool IsValid, string? WarningMessage, BarcodeSymbology ResolvedSymbology) ValidateBarcode(
        string? code, BarcodeSymbology requestedSymbology)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return (true, null, requestedSymbology);
        }

        switch (requestedSymbology)
        {
            case BarcodeSymbology.Ean13:
            {
                string digitsOnly = new(code.Where(char.IsDigit).ToArray());
                if (digitsOnly.Length != 12 && digitsOnly.Length != 13)
                {
                    return (false, "EAN-13 requires 12 or 13 digits. Falling back to Code 128.", BarcodeSymbology.Code128);
                }
                return (true, null, BarcodeSymbology.Ean13);
            }

            case BarcodeSymbology.Code39:
            {
                // Code 39 allows uppercase A-Z, 0-9, space, - . $ / + %
                bool valid = code.All(c =>
                    (c >= '0' && c <= '9') ||
                    (c >= 'A' && c <= 'Z') ||
                    " -. $/+%".Contains(c));

                if (!valid)
                {
                    return (false, "Code 39 only supports uppercase alphanumeric and basic symbols (-.$/+%). Falling back to Code 128.", BarcodeSymbology.Code128);
                }
                return (true, null, BarcodeSymbology.Code39);
            }

            case BarcodeSymbology.Code128:
            case BarcodeSymbology.QrCode:
            default:
                return (true, null, requestedSymbology);
        }
    }
}
