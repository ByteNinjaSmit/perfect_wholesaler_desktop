using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace POS.Client.Views.Reports.Controls;

/// <summary>Two-tab switch strip shared by the bill-list reports (Bills | accounts-by-group).</summary>
public partial class ReportTabStrip : UserControl
{
    public static readonly DependencyProperty FirstHeaderProperty = DependencyProperty.Register(
        nameof(FirstHeader), typeof(string), typeof(ReportTabStrip), new PropertyMetadata("Bills"));
    public static readonly DependencyProperty SecondHeaderProperty = DependencyProperty.Register(
        nameof(SecondHeader), typeof(string), typeof(ReportTabStrip), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty IsSecondActiveProperty = DependencyProperty.Register(
        nameof(IsSecondActive), typeof(bool), typeof(ReportTabStrip), new PropertyMetadata(false));
    public static readonly DependencyProperty FirstCommandProperty = DependencyProperty.Register(
        nameof(FirstCommand), typeof(ICommand), typeof(ReportTabStrip), new PropertyMetadata(null));
    public static readonly DependencyProperty SecondCommandProperty = DependencyProperty.Register(
        nameof(SecondCommand), typeof(ICommand), typeof(ReportTabStrip), new PropertyMetadata(null));

    public string FirstHeader { get => (string)GetValue(FirstHeaderProperty); set => SetValue(FirstHeaderProperty, value); }
    public string SecondHeader { get => (string)GetValue(SecondHeaderProperty); set => SetValue(SecondHeaderProperty, value); }
    public bool IsSecondActive { get => (bool)GetValue(IsSecondActiveProperty); set => SetValue(IsSecondActiveProperty, value); }
    public ICommand? FirstCommand { get => (ICommand?)GetValue(FirstCommandProperty); set => SetValue(FirstCommandProperty, value); }
    public ICommand? SecondCommand { get => (ICommand?)GetValue(SecondCommandProperty); set => SetValue(SecondCommandProperty, value); }

    public ReportTabStrip() => InitializeComponent();
}
