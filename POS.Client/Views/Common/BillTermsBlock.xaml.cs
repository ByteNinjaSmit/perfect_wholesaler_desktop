using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

/// <summary>Return / refund terms block shared by the customer bill layouts.</summary>
public partial class BillTermsBlock : UserControl
{
    public static readonly DependencyProperty TitleAlignmentProperty =
        DependencyProperty.Register(nameof(TitleAlignment), typeof(HorizontalAlignment), typeof(BillTermsBlock),
            new PropertyMetadata(HorizontalAlignment.Center));

    /// <summary>Where the heading sits: centred on thermal rolls, left on A4.</summary>
    public HorizontalAlignment TitleAlignment
    {
        get => (HorizontalAlignment)GetValue(TitleAlignmentProperty);
        set => SetValue(TitleAlignmentProperty, value);
    }

    public BillTermsBlock() => InitializeComponent();
}
