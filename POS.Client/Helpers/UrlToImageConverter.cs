using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace POS.Client.Helpers;

/// <summary>
/// Binds a remote image URL (http/https) or a local path to an
/// <see cref="BitmapImage"/>. Loads fully into memory (OnLoad) so the source
/// file/stream is not locked, and returns null on any failure so the bound
/// <c>Image</c> simply renders nothing instead of throwing.
/// </summary>
public class UrlToImageConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var url = value as string;
        if (string.IsNullOrWhiteSpace(url)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.UriSource = new Uri(url, UriKind.Absolute);
            bmp.EndInit();
            if (bmp.CanFreeze) bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
