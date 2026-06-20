using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace POS.Client.Helpers;

/// <summary>
/// Converts a color string (e.g. "#2E7D32") to a SolidColorBrush for binding
/// scenarios where a Brush is required. Falls back to gray on parse failure.
/// </summary>
public class StringToBrushConverter : IValueConverter
{
    private static readonly Brush Fallback = new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            try
            {
                var converted = new BrushConverter().ConvertFromString(s);
                if (converted is Brush brush) return brush;
            }
            catch { /* fall through */ }
        }
        return Fallback;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
