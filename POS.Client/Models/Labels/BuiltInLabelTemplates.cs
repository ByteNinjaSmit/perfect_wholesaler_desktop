namespace POS.Client.Models.Labels;

/// <summary>
/// Pre-configured built-in templates reproducing the 4 stock label sizes from BarcodeLabelPrinter.
/// Built-in templates are read-only; users can duplicate them to customize.
/// </summary>
public static class BuiltInLabelTemplates
{
    public static readonly Guid Id48x20 = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid Id66x35 = Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid Id50x30 = Guid.Parse("00000000-0000-0000-0000-000000000003");
    public static readonly Guid Id70x40 = Guid.Parse("00000000-0000-0000-0000-000000000004");

    public static IReadOnlyList<LabelTemplate> All => new List<LabelTemplate>
    {
        Create48x20(),
        Create66x35(),
        Create50x30(),
        Create70x40()
    };

    public static LabelTemplate Create48x20() => new()
    {
        Id = Id48x20,
        Name = "48 × 20 mm (4 cols)",
        WidthMm = 48,
        HeightMm = 20,
        Columns = 4,
        Rows = 14,
        ColumnGapMm = 2,
        RowGapMm = 1,
        PageMarginsMm = new LabelPageMargins(2.0, 0.0, 0.0, 2.0),
        PaperKind = LabelPaperKind.A4,
        Orientation = LabelOrientation.Portrait,
        BorderStyle = LabelBorderStyle.Hairline,
        IsBuiltIn = true,
        IsDefault = true,
        Elements = new List<LabelElement>
        {
            new()
            {
                Kind = LabelElementKind.BusinessName,
                Visible = true,
                XMm = 2.0,
                YMm = 1.0,
                WidthMm = 44.0,
                HeightMm = 3.5,
                FontSizePt = 7.0,
                Bold = true,
                Align = LabelAlignment.Center
            },
            new()
            {
                Kind = LabelElementKind.Barcode,
                Visible = true,
                XMm = 6.5,
                YMm = 4.8,
                WidthMm = 35.0,
                HeightMm = 7.2,
                BarcodeFormat = BarcodeSymbology.Code128,
                ShowBarcodeText = false
            },
            new()
            {
                Kind = LabelElementKind.ProductName,
                Visible = true,
                XMm = 2.0,
                YMm = 13.0,
                WidthMm = 28.0,
                HeightMm = 5.0,
                FontSizePt = 7.5,
                Bold = true,
                Align = LabelAlignment.Left,
                AutoShrink = true
            },
            new()
            {
                Kind = LabelElementKind.RetailRate,
                Visible = true,
                XMm = 30.0,
                YMm = 13.0,
                WidthMm = 16.0,
                HeightMm = 5.0,
                FontSizePt = 8.0,
                Bold = true,
                Align = LabelAlignment.Right,
                Prefix = ""
            }
        }
    };

    public static LabelTemplate Create66x35() => new()
    {
        Id = Id66x35,
        Name = "66 × 35 mm (3 cols)",
        WidthMm = 66,
        HeightMm = 35,
        Columns = 3,
        Rows = 8,
        ColumnGapMm = 2,
        RowGapMm = 1,
        PageMarginsMm = new LabelPageMargins(2.0, 0.0, 0.0, 2.0),
        PaperKind = LabelPaperKind.A4,
        Orientation = LabelOrientation.Portrait,
        BorderStyle = LabelBorderStyle.Hairline,
        IsBuiltIn = true,
        IsDefault = false,
        Elements = new List<LabelElement>
        {
            new()
            {
                Kind = LabelElementKind.BusinessName,
                Visible = true,
                XMm = 3.0,
                YMm = 2.0,
                WidthMm = 60.0,
                HeightMm = 5.0,
                FontSizePt = 10.0,
                Bold = true,
                Align = LabelAlignment.Center
            },
            new()
            {
                Kind = LabelElementKind.Barcode,
                Visible = true,
                XMm = 13.0,
                YMm = 8.0,
                WidthMm = 40.0,
                HeightMm = 13.5,
                BarcodeFormat = BarcodeSymbology.Code128,
                ShowBarcodeText = false
            },
            new()
            {
                Kind = LabelElementKind.ProductName,
                Visible = true,
                XMm = 3.0,
                YMm = 23.5,
                WidthMm = 40.0,
                HeightMm = 8.0,
                FontSizePt = 10.5,
                Bold = true,
                Align = LabelAlignment.Left,
                AutoShrink = true
            },
            new()
            {
                Kind = LabelElementKind.RetailRate,
                Visible = true,
                XMm = 44.0,
                YMm = 23.5,
                WidthMm = 19.0,
                HeightMm = 8.0,
                FontSizePt = 11.5,
                Bold = true,
                Align = LabelAlignment.Right,
                Prefix = ""
            }
        }
    };

    public static LabelTemplate Create50x30() => new()
    {
        Id = Id50x30,
        Name = "50 × 30 mm (4 cols)",
        WidthMm = 50,
        HeightMm = 30,
        Columns = 4,
        Rows = 9,
        ColumnGapMm = 2,
        RowGapMm = 1,
        PageMarginsMm = new LabelPageMargins(2.0, 0.0, 0.0, 2.0),
        PaperKind = LabelPaperKind.A4,
        Orientation = LabelOrientation.Portrait,
        BorderStyle = LabelBorderStyle.Hairline,
        IsBuiltIn = true,
        IsDefault = false,
        Elements = new List<LabelElement>
        {
            new()
            {
                Kind = LabelElementKind.BusinessName,
                Visible = true,
                XMm = 2.5,
                YMm = 2.0,
                WidthMm = 45.0,
                HeightMm = 4.5,
                FontSizePt = 9.0,
                Bold = true,
                Align = LabelAlignment.Center
            },
            new()
            {
                Kind = LabelElementKind.Barcode,
                Visible = true,
                XMm = 7.5,
                YMm = 7.5,
                WidthMm = 35.0,
                HeightMm = 11.5,
                BarcodeFormat = BarcodeSymbology.Code128,
                ShowBarcodeText = false
            },
            new()
            {
                Kind = LabelElementKind.ProductName,
                Visible = true,
                XMm = 2.5,
                YMm = 21.0,
                WidthMm = 30.0,
                HeightMm = 7.0,
                FontSizePt = 9.5,
                Bold = true,
                Align = LabelAlignment.Left,
                AutoShrink = true
            },
            new()
            {
                Kind = LabelElementKind.RetailRate,
                Visible = true,
                XMm = 33.0,
                YMm = 21.0,
                WidthMm = 14.5,
                HeightMm = 7.0,
                FontSizePt = 10.5,
                Bold = true,
                Align = LabelAlignment.Right,
                Prefix = ""
            }
        }
    };

    public static LabelTemplate Create70x40() => new()
    {
        Id = Id70x40,
        Name = "70 × 40 mm (2 cols)",
        WidthMm = 70,
        HeightMm = 40,
        Columns = 2,
        Rows = 7,
        ColumnGapMm = 2,
        RowGapMm = 1,
        PageMarginsMm = new LabelPageMargins(2.0, 0.0, 0.0, 2.0),
        PaperKind = LabelPaperKind.A4,
        Orientation = LabelOrientation.Portrait,
        BorderStyle = LabelBorderStyle.Hairline,
        IsBuiltIn = true,
        IsDefault = false,
        Elements = new List<LabelElement>
        {
            new()
            {
                Kind = LabelElementKind.BusinessName,
                Visible = true,
                XMm = 3.0,
                YMm = 2.5,
                WidthMm = 64.0,
                HeightMm = 6.0,
                FontSizePt = 11.0,
                Bold = true,
                Align = LabelAlignment.Center
            },
            new()
            {
                Kind = LabelElementKind.Barcode,
                Visible = true,
                XMm = 15.0,
                YMm = 9.5,
                WidthMm = 40.0,
                HeightMm = 15.5,
                BarcodeFormat = BarcodeSymbology.Code128,
                ShowBarcodeText = false
            },
            new()
            {
                Kind = LabelElementKind.ProductName,
                Visible = true,
                XMm = 3.0,
                YMm = 27.0,
                WidthMm = 42.0,
                HeightMm = 9.5,
                FontSizePt = 11.5,
                Bold = true,
                Align = LabelAlignment.Left,
                AutoShrink = true
            },
            new()
            {
                Kind = LabelElementKind.RetailRate,
                Visible = true,
                XMm = 46.0,
                YMm = 27.0,
                WidthMm = 21.0,
                HeightMm = 9.5,
                FontSizePt = 13.0,
                Bold = true,
                Align = LabelAlignment.Right,
                Prefix = ""
            }
        }
    };
}
