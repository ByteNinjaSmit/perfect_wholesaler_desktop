using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

public partial class ListStateOverlay : UserControl
{
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(string), typeof(ListStateOverlay), new PropertyMetadata("🗂"));

    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(ListStateOverlay),
            new PropertyMetadata("Nothing found"));

    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(ListStateOverlay),
            new PropertyMetadata("Could not load the list"));

    public string ErrorTitle { get => (string)GetValue(ErrorTitleProperty); set => SetValue(ErrorTitleProperty, value); }
    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string EmptyText { get => (string)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

    public ListStateOverlay() => InitializeComponent();
}
