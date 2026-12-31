using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Messaging;

/// <summary>Placeholder buttons of a message box.</summary>
public partial class PlaceholderBar : UserControl
{
    public static readonly DependencyProperty TargetProperty =
        DependencyProperty.Register(nameof(Target), typeof(TextBox), typeof(PlaceholderBar));

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IEnumerable), typeof(PlaceholderBar),
            new PropertyMetadata(null, (d, e) => ((PlaceholderBar)d).Buttons.ItemsSource = (IEnumerable?)e.NewValue));

    public TextBox? Target { get => (TextBox?)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    public IEnumerable? Items { get => (IEnumerable?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }

    public PlaceholderBar() => InitializeComponent();

    private void OnInsert(object sender, RoutedEventArgs e)
    {
        if (Target is not { } box || sender is not Button { Tag: string token }) return;
        box.SelectedText = token;
        box.CaretIndex = box.SelectionStart + token.Length;
        box.Focus();
    }
}
