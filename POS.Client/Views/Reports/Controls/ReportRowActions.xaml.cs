using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace POS.Client.Views.Reports.Controls;

/// <summary>
/// Right-hand "Actions" cell of the bill-list report grids: View, Receive and up to two print copies as compact
/// buttons that act on THEIR row. Built once and reused by every report — a report supplies only its commands and the
/// per-row / permission flags. Clicking a button selects the row in the host grid first (so selection-based view-model
/// commands and the payments strip follow) and then runs the command with the row as its parameter.
/// </summary>
public partial class ReportRowActions : UserControl
{
    public const string ViewLabel = "View";
    public const string ReceiveLabel = "Receive";

    public static readonly DependencyProperty ViewCommandProperty = Register<ICommand?>(nameof(ViewCommand), null);
    public static readonly DependencyProperty ReceiveCommandProperty = Register<ICommand?>(nameof(ReceiveCommand), null);
    public static readonly DependencyProperty PrintCommandProperty = Register<ICommand?>(nameof(PrintCommand), null);
    public static readonly DependencyProperty Print2CommandProperty = Register<ICommand?>(nameof(Print2Command), null);

    /// <summary>Page permission flags (e.g. CanReceivePayment, CanPrintSaleCopy).</summary>
    public static readonly DependencyProperty CanReceiveProperty = Register(nameof(CanReceive), true);
    public static readonly DependencyProperty CanPrintProperty = Register(nameof(CanPrint), true);
    public static readonly DependencyProperty CanPrint2Property = Register(nameof(CanPrint2), true);

    /// <summary>Per-row eligibility (e.g. Receive only when the row has a due and is not cancelled).</summary>
    public static readonly DependencyProperty ReceiveEligibleProperty = Register(nameof(ReceiveEligible), true);

    public static readonly DependencyProperty PrintTextProperty = Register(nameof(PrintText), "Print");
    public static readonly DependencyProperty Print2TextProperty = Register(nameof(Print2Text), "Print");
    public static readonly DependencyProperty ReceiveTextProperty = Register(nameof(ReceiveText), ReceiveLabel);
    public static readonly DependencyProperty ViewTextProperty = Register(nameof(ViewText), ViewLabel);

    /// <summary>Optional solid colour of the Receive button (e.g. green receive, red pay); null keeps the shared look.</summary>
    public static readonly DependencyProperty ReceiveBrushProperty = Register<Brush?>(nameof(ReceiveBrush), null);
    /// <summary>
    /// Optional layout with the main action first (Receive, Print, View). A row that cannot use a button keeps its
    /// space, so the buttons stay in line down the grid.
    /// </summary>
    public static readonly DependencyProperty FixedSlotsProperty = Register(nameof(FixedSlots), false);
    private const double FixedSlotButtonWidth = 68;

    public Brush? ReceiveBrush { get => (Brush?)GetValue(ReceiveBrushProperty); set => SetValue(ReceiveBrushProperty, value); }
    public bool FixedSlots { get => (bool)GetValue(FixedSlotsProperty); set => SetValue(FixedSlotsProperty, value); }

    public ICommand? ViewCommand { get => (ICommand?)GetValue(ViewCommandProperty); set => SetValue(ViewCommandProperty, value); }
    public ICommand? ReceiveCommand { get => (ICommand?)GetValue(ReceiveCommandProperty); set => SetValue(ReceiveCommandProperty, value); }
    public ICommand? PrintCommand { get => (ICommand?)GetValue(PrintCommandProperty); set => SetValue(PrintCommandProperty, value); }
    public ICommand? Print2Command { get => (ICommand?)GetValue(Print2CommandProperty); set => SetValue(Print2CommandProperty, value); }

    public bool CanReceive { get => (bool)GetValue(CanReceiveProperty); set => SetValue(CanReceiveProperty, value); }
    public bool CanPrint { get => (bool)GetValue(CanPrintProperty); set => SetValue(CanPrintProperty, value); }
    public bool CanPrint2 { get => (bool)GetValue(CanPrint2Property); set => SetValue(CanPrint2Property, value); }
    public bool ReceiveEligible { get => (bool)GetValue(ReceiveEligibleProperty); set => SetValue(ReceiveEligibleProperty, value); }

    public string PrintText { get => (string)GetValue(PrintTextProperty); set => SetValue(PrintTextProperty, value); }
    public string Print2Text { get => (string)GetValue(Print2TextProperty); set => SetValue(Print2TextProperty, value); }
    public string ReceiveText { get => (string)GetValue(ReceiveTextProperty); set => SetValue(ReceiveTextProperty, value); }
    public string ViewText { get => (string)GetValue(ViewTextProperty); set => SetValue(ViewTextProperty, value); }

    public ReportRowActions()
    {
        InitializeComponent();
        Refresh();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(ReportRowActions),
            new PropertyMetadata(defaultValue, (d, _) => ((ReportRowActions)d).Refresh()));

    /// <summary>Show each button only while it has a command, the permission is granted and the row is eligible.</summary>
    private void Refresh()
    {
        if (ViewButton == null) return; // property set during InitializeComponent
        ViewButton.Content = ViewText;
        ReceiveButton.Content = ReceiveText;
        PrintButton.Content = PrintText;
        Print2Button.Content = Print2Text;
        ViewButton.Visibility = Show(ViewCommand != null);
        ReceiveButton.Visibility = Slot(ReceiveCommand, CanReceive && ReceiveEligible);
        PrintButton.Visibility = Slot(PrintCommand, CanPrint);
        Print2Button.Visibility = Show(Print2Command != null && CanPrint2);
        ApplyReceiveBrush();
        if (FixedSlots) ApplyFixedSlots();
    }

    private Visibility Slot(ICommand? command, bool allowed) =>
        command == null ? Visibility.Collapsed
        : allowed ? Visibility.Visible
        : FixedSlots ? Visibility.Hidden : Visibility.Collapsed;

    private void ApplyReceiveBrush()
    {
        if (ReceiveBrush == null) return;
        ReceiveButton.Background = ReceiveBrush;
        ReceiveButton.BorderBrush = ReceiveBrush;
        ReceiveButton.Foreground = Brushes.White;
    }

    private void ApplyFixedSlots()
    {
        ReceiveButton.MinWidth = PrintButton.MinWidth = FixedSlotButtonWidth;
        if (Host.Children.IndexOf(ReceiveButton) == 0) return;
        Host.Children.Remove(ReceiveButton);
        Host.Children.Remove(ViewButton);
        Host.Children.Insert(0, ReceiveButton);
        Host.Children.Add(ViewButton);
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void OnViewClick(object sender, RoutedEventArgs e) => Run(ViewCommand);
    private void OnReceiveClick(object sender, RoutedEventArgs e) => Run(ReceiveCommand);
    private void OnPrintClick(object sender, RoutedEventArgs e) => Run(PrintCommand);
    private void OnPrint2Click(object sender, RoutedEventArgs e) => Run(Print2Command);

    /// <summary>Select this row in the host grid, then run the command with the row as its parameter.</summary>
    private void Run(ICommand? command)
    {
        if (command == null) return;
        var row = DataContext;
        if (row != null) FindAncestor<DataGrid>(this)?.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, row);
        if (command.CanExecute(row)) command.Execute(row);
    }

    private static T? FindAncestor<T>(DependencyObject start) where T : DependencyObject
    {
        for (var node = VisualTreeHelper.GetParent(start); node != null; node = VisualTreeHelper.GetParent(node))
            if (node is T match) return match;
        return null;
    }
}
