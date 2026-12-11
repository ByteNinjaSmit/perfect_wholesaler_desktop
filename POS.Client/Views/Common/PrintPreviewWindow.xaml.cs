using System.Windows;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Services;

namespace POS.Client.Views.Common;

/// <summary>
/// Generic print preview for any <see cref="PrintJob"/> (report tables, statements): shows the rendered
/// pages with Print / Save PDF / Close. Print honours Printer Settings through <see cref="PrintOutput.Print"/>.
/// </summary>
public partial class PrintPreviewWindow : Window
{
    private readonly PrintJob _job;

    public PrintPreviewWindow(PrintJob job)
    {
        InitializeComponent();
        _job = job;
        Title = $"Print Preview - {job.Title}";
        PrintPreviewChrome.ApplyReportFooter(PrintButton, SavePdfButton, CloseButton);
        try
        {
            PagesHost.ItemsSource = PrintOutput.RenderPreviewPages(job);
        }
        catch (Exception ex)
        {
            DialogService.Error($"Could not build the preview.\n\n{ex.Message}", "Print Preview");
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { DoPrint(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void DoPrint()
    {
        // The user already reviewed the document here: no Windows print dialog.
        var result = PrintOutput.Print(new PrintJob
        {
            Title = _job.Title,
            FileStem = _job.FileStem,
            Paper = _job.Paper,
            Root = _job.Root,
            Paginator = _job.Paginator,
            CustomPageSizePx = _job.CustomPageSizePx,
            DocumentKey = _job.DocumentKey,
            Silent = true,
            NoDialog = true,
        });
        if (result.Done) Close();
    }

    private void Print_Click(object sender, RoutedEventArgs e) => DoPrint();

    private void SavePdf_Click(object sender, RoutedEventArgs e) => PrintOutput.SavePdf(_job);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
