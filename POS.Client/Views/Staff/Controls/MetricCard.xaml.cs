using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Staff.Controls;

public partial class MetricCard : UserControl
{
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title));
    public static readonly DependencyProperty ValueProperty = Register(nameof(Value));
    public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption));
    public static readonly DependencyProperty BadgeProperty = Register(nameof(Badge),
        (d, e) => ((MetricCard)d).ShowBadge((string?)e.NewValue));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    /// <summary>Red badge next to the value; hidden while empty.</summary>
    public string Badge { get => (string)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }

    public MetricCard()
    {
        InitializeComponent();
        ShowBadge(Badge);
    }

    private void ShowBadge(string? text) =>
        BadgeBorder.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    private static DependencyProperty Register(string name, PropertyChangedCallback? changed = null) =>
        DependencyProperty.Register(name, typeof(string), typeof(MetricCard), new PropertyMetadata(string.Empty, changed));
}
