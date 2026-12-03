using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace POS.Client.Helpers;

/// <summary>
/// Bill status → Visibility for hold-only row actions (the trash / cancel icon in
/// the Today's panels). Visible only for held (draft) bills; saved bills collapse it.
/// </summary>
public sealed class HoldStatusToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => BillLifecycle.IsHold(value as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
