using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace POS.Client.Views.Reports.Controls;

public partial class ChoiceChips : UserControl
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(ChoiceChips));

    /// <summary>Runs with the value of the clicked chip.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public ChoiceChips() => InitializeComponent();
}
