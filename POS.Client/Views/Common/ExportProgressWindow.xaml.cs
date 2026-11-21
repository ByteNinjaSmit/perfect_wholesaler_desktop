using System.Diagnostics;
using System.IO;
using System.Windows;
using POS.Client.Services.Export;

namespace POS.Client.Views.Common;

/// <summary>
/// Export progress (rows fetched out of total + Cancel) and, once the file is written, the
/// "Exported N rows - Open file / Open folder / Close" prompt. Owned by the active window, which is
/// disabled while the export runs so the dialog behaves modally without blocking the async flow.
/// </summary>
public partial class ExportProgressWindow : Window
{
    private const string FetchingHeading = "Exporting...";
    private const string DoneHeading = "Export complete";
    private const double PercentMax = 100;

    private readonly CancellationTokenSource? _cts;
    private readonly Window? _owner;
    private readonly string? _path;
    private bool _finished;

    private ExportProgressWindow(Window? owner, CancellationTokenSource? cts, string? path)
    {
        InitializeComponent();
        _owner = owner;
        _cts = cts;
        _path = path;
        if (owner != null && owner.IsVisible) { Owner = owner; owner.IsEnabled = false; }
        Closed += (_, _) => { if (_owner != null) { _owner.IsEnabled = true; _owner.Activate(); } };
    }

    /// <summary>Shows the progress window; cancelling (button or X) cancels <paramref name="cts"/>.</summary>
    public static ExportProgressWindow ShowProgress(Window? owner, CancellationTokenSource cts, string title)
    {
        var win = new ExportProgressWindow(owner, cts, null) { Title = title };
        win.HeadingText.Text = FetchingHeading;
        win.DetailText.Text = "Fetching rows...";
        win.OpenFileButton.Visibility = win.OpenFolderButton.Visibility = win.CloseButton.Visibility = Visibility.Collapsed;
        win.Closing += (_, _) => { if (!win._finished) win._cts?.Cancel(); };
        win.Show();
        return win;
    }

    /// <summary>The post-export prompt: Open file / Open folder / Close.</summary>
    public static void ShowResult(Window? owner, string path, int rowCount, string? note)
    {
        var win = new ExportProgressWindow(owner, null, path) { Title = "Export" };
        win._finished = true;
        win.HeadingText.Text = DoneHeading;
        win.DetailText.Text = $"Exported {rowCount:N0} rows.{(string.IsNullOrEmpty(note) ? string.Empty : "\n" + note)}\n\n{path}";
        win.Bar.Visibility = win.CancelButton.Visibility = Visibility.Collapsed;
        win.ShowDialog();
    }

    public void Report(ExportProgress p)
    {
        Bar.Value = p.Total <= 0 ? PercentMax : PercentMax * p.Fetched / p.Total;
        DetailText.Text = $"Fetched {p.Fetched:N0} of {p.Total:N0} rows...";
    }

    /// <summary>Closes the progress window without cancelling (work finished or failed).</summary>
    public void Finish()
    {
        _finished = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        CancelButton.IsEnabled = false;
        DetailText.Text = "Cancelling...";
        _cts?.Cancel();
    }

    private void OnOpenFileClick(object sender, RoutedEventArgs e)
    {
        Launch(new ProcessStartInfo(_path!) { UseShellExecute = true });
        Close();
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        Launch(new ProcessStartInfo("explorer.exe", $"/select,\"{_path}\"") { UseShellExecute = true });
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private static void Launch(ProcessStartInfo info)
    {
        try { Process.Start(info); }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            POS.Client.Services.DialogService.Warning($"Could not open it: {ex.Message}", "Export");
        }
    }
}
