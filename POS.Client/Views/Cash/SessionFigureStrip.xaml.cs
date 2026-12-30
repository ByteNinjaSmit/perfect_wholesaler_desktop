using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;

namespace POS.Client.Views.Cash;

/// <summary>The figures of a cash session in one strip, shared by the open-session card and the session window.</summary>
public partial class SessionFigureStrip : UserControl
{
    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IReadOnlyList<FigureItem>), typeof(SessionFigureStrip));

    public IReadOnlyList<FigureItem>? Items
    {
        get => (IReadOnlyList<FigureItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public SessionFigureStrip() => InitializeComponent();
}
