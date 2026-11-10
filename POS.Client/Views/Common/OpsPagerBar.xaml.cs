using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

public partial class OpsPagerBar : UserControl
{
    public static readonly DependencyProperty NounProperty =
        DependencyProperty.Register(nameof(Noun), typeof(string), typeof(OpsPagerBar), new PropertyMetadata("records"));

    /// <summary>Optional extra content (e.g. a totals badge) shown beside the record count.</summary>
    public static readonly DependencyProperty SummaryProperty =
        DependencyProperty.Register(nameof(Summary), typeof(object), typeof(OpsPagerBar), new PropertyMetadata(null));

    public string Noun { get => (string)GetValue(NounProperty); set => SetValue(NounProperty, value); }
    public object? Summary { get => GetValue(SummaryProperty); set => SetValue(SummaryProperty, value); }

    public OpsPagerBar() => InitializeComponent();
}
