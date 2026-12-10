using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Staff.Controls;

public partial class StatusPill : UserControl
{
    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(nameof(State), typeof(string), typeof(StatusPill), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatusPill), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty IsLockedProperty =
        DependencyProperty.Register(nameof(IsLocked), typeof(bool), typeof(StatusPill), new PropertyMetadata(false));

    public string State { get => (string)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public bool IsLocked { get => (bool)GetValue(IsLockedProperty); set => SetValue(IsLockedProperty, value); }

    public StatusPill() => InitializeComponent();
}
