using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

public partial class OpsTitleBar : UserControl
{
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(string), typeof(OpsTitleBar), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(OpsTitleBar), new PropertyMetadata(string.Empty));

    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public OpsTitleBar() => InitializeComponent();
}
