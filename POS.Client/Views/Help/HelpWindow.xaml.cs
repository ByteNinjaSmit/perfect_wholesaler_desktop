using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.Helpers;
using POS.Client.ViewModels.Help;

namespace POS.Client.Views.Help;

/// <summary>
/// Non-modal Help window owned by <see cref="MainWindow"/>; the opener keeps a
/// single instance and re-targets it with <see cref="ShowSection"/>.
/// </summary>
public partial class HelpWindow : Window
{
    private const double A4WidthPx = 793.7, A4HeightPx = 1122.5, PageMarginPx = 48, PrintFontSize = 11;
    private const string PrintFileStem = "KeyboardShortcuts";

    private readonly HelpViewModel _vm;

    public HelpWindow(HelpViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.PrintRequested += PrintText;
        Closed += (_, _) =>
        {
            vm.PrintRequested -= PrintText;
            ScreenShortcutGuard.NotifyHelpClosed();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            // Esc clears an active search first, then closes; it never reaches the screen behind.
            if (vm.IsSearching) vm.ClearSearchCommand.Execute(null);
            else Close();
            e.Handled = true;
        };
    }

    /// <summary>Jump to the section for a navigation key (or a <see cref="Constants.HelpTargets"/> value).</summary>
    public void ShowSection(string? section)
    {
        _vm.ShowFor(section);
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        SearchBox.Focus();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e) => SearchBox.Focus();

    // Prints (or saves as PDF when no printer is available) the text currently shown.
    private static void PrintText(string title, string text)
    {
        var doc = new FlowDocument
        {
            PageWidth = A4WidthPx,
            PageHeight = A4HeightPx,
            ColumnWidth = A4WidthPx,
            PagePadding = new Thickness(PageMarginPx),
            FontFamily = new FontFamily("Consolas"),
            FontSize = PrintFontSize,
            Foreground = Brushes.Black,
        };
        foreach (var line in text.Split('\n'))
            doc.Blocks.Add(new Paragraph(new Run(line.TrimEnd('\r'))) { Margin = new Thickness(0) });

        PrintOutput.Print(new PrintJob
        {
            Title = title,
            FileStem = PrintFileStem,
            Paper = PrintPaper.A4,
            Paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator,
        });
    }
}
