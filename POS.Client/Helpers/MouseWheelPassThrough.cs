using System.Windows;
using System.Windows.Input;

namespace POS.Client.Helpers;

/// <summary>
/// For a list that never scrolls on its own inside a scrolling page (a short DataGrid swallows the wheel):
/// <c>helpers:MouseWheelPassThrough.IsEnabled="True"</c> hands the wheel to the page.
/// </summary>
public static class MouseWheelPassThrough
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(MouseWheelPassThrough), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element) return;
        element.PreviewMouseWheel -= Forward;
        if ((bool)e.NewValue) element.PreviewMouseWheel += Forward;
    }

    private static void Forward(object sender, MouseWheelEventArgs e)
    {
        if (sender is not FrameworkElement { Parent: UIElement parent }) return;
        e.Handled = true;
        parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
        {
            RoutedEvent = UIElement.MouseWheelEvent,
            Source = sender,
        });
    }
}
