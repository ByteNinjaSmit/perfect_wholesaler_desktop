using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace POS.Client.Helpers;

/// <summary>
/// Bill status → Visibility for row actions in the Today's panels.
/// Default: visible only for held (draft) bills (trash / cancel icon).
/// With <c>ConverterParameter=Invert</c>: visible only for saved bills (print icon:
/// an unsaved draft cannot be printed).
/// </summary>
public sealed class HoldStatusToVisibilityConverter : IValueConverter
{
    public const string InvertParameter = "Invert";

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isHold = BillLifecycle.IsHold(value as string);
        var invert = string.Equals(parameter as string, InvertParameter, StringComparison.OrdinalIgnoreCase);
        return isHold != invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
