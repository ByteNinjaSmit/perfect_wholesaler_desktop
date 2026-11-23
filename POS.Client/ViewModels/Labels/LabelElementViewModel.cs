using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Models.Labels;

namespace POS.Client.ViewModels.Labels;

public sealed partial class LabelElementViewModel : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [ObservableProperty] private LabelElementKind _kind = LabelElementKind.ProductName;
    [ObservableProperty] private bool _visible = true;
    [ObservableProperty] private double _xMm;
    [ObservableProperty] private double _yMm;
    [ObservableProperty] private double _widthMm = 30.0;
    [ObservableProperty] private double _heightMm = 6.0;
    [ObservableProperty] private double _fontSizePt = 9.0;
    [ObservableProperty] private bool _bold;
    [ObservableProperty] private LabelAlignment _align = LabelAlignment.Left;
    [ObservableProperty] private string? _prefix;
    [ObservableProperty] private int _maxLines = 1;
    [ObservableProperty] private bool _autoShrink = true;
    [ObservableProperty] private BarcodeSymbology _barcodeFormat = BarcodeSymbology.Code128;
    [ObservableProperty] private bool _showBarcodeText;
    [ObservableProperty] private string? _customText;
    [ObservableProperty] private bool _isSelected;

    public bool IsBarcode => Kind == LabelElementKind.Barcode;
    public bool IsCustomText => Kind == LabelElementKind.CustomText;

    partial void OnKindChanged(LabelElementKind value)
    {
        OnPropertyChanged(nameof(IsBarcode));
        OnPropertyChanged(nameof(IsCustomText));
        OnPropertyChanged(nameof(DisplayName));
    }

    public string DisplayName => Kind switch
    {
        LabelElementKind.BusinessName => "Business Name",
        LabelElementKind.StoreName => "Store Name",
        LabelElementKind.ProductName => "Product Name",
        LabelElementKind.Barcode => "Barcode (Bars)",
        LabelElementKind.BarcodeText => "Barcode Text",
        LabelElementKind.Mrp => "MRP",
        LabelElementKind.RetailRate => "Retail Rate",
        LabelElementKind.WholesaleRate => "Wholesale Rate",
        LabelElementKind.Unit => "Unit",
        LabelElementKind.HsnCode => "HSN Code",
        LabelElementKind.GstPercent => "GST %",
        LabelElementKind.Sku => "SKU / Code",
        LabelElementKind.CustomText => "Custom Text",
        LabelElementKind.PackedDate => "Packed Date",
        _ => Kind.ToString()
    };

    public LabelElement ToModel() => new()
    {
        Id = Id,
        Kind = Kind,
        Visible = Visible,
        XMm = XMm,
        YMm = YMm,
        WidthMm = WidthMm,
        HeightMm = HeightMm,
        FontSizePt = FontSizePt,
        Bold = Bold,
        Align = Align,
        Prefix = Prefix,
        MaxLines = MaxLines,
        AutoShrink = AutoShrink,
        BarcodeFormat = BarcodeFormat,
        ShowBarcodeText = ShowBarcodeText,
        CustomText = CustomText
    };

    public static LabelElementViewModel FromModel(LabelElement el) => new()
    {
        Id = el.Id,
        Kind = el.Kind,
        Visible = el.Visible,
        XMm = el.XMm,
        YMm = el.YMm,
        WidthMm = el.WidthMm,
        HeightMm = el.HeightMm,
        FontSizePt = el.FontSizePt,
        Bold = el.Bold,
        Align = el.Align,
        Prefix = el.Prefix,
        MaxLines = el.MaxLines,
        AutoShrink = el.AutoShrink,
        BarcodeFormat = el.BarcodeFormat,
        ShowBarcodeText = el.ShowBarcodeText,
        CustomText = el.CustomText
    };

    public void Nudge(double dxMm, double dyMm, double maxW, double maxH)
    {
        double newX = Math.Round((XMm + dxMm) / LabelDesignerConstants.GridSnapMm) * LabelDesignerConstants.GridSnapMm;
        double newY = Math.Round((YMm + dyMm) / LabelDesignerConstants.GridSnapMm) * LabelDesignerConstants.GridSnapMm;

        XMm = Math.Clamp(newX, 0, Math.Max(0, maxW - WidthMm));
        YMm = Math.Clamp(newY, 0, Math.Max(0, maxH - HeightMm));
    }
}
