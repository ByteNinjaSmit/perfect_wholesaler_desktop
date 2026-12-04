using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Labels;

namespace POS.Client.Views.Common;

/// <summary>"Shop online" promotion (QR code + website) shared by the customer bill layouts.</summary>
public partial class StorePromoBlock : UserControl
{
    /// <summary>Generated once and shared: the URL never changes at runtime.</summary>
    private static readonly Lazy<ImageSource?> SharedQr = new(() =>
        BarcodeLabelPrinter.GenerateBarcodeImage(
            StorePromotion.WebsiteUrl, BarcodeSymbology.QrCode, StorePromotion.QrPixels, StorePromotion.QrPixels));

    public static readonly DependencyProperty QrSizeProperty =
        DependencyProperty.Register(nameof(QrSize), typeof(double), typeof(StorePromoBlock), new PropertyMetadata(64.0));

    /// <summary>Printed QR edge in device-independent units.</summary>
    public double QrSize
    {
        get => (double)GetValue(QrSizeProperty);
        set => SetValue(QrSizeProperty, value);
    }

    public ImageSource? QrImage => SharedQr.Value;

    public StorePromoBlock() => InitializeComponent();
}
