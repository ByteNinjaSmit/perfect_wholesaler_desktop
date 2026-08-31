using System;
using System.ComponentModel;
using System.Windows;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>
/// Presents a pending update and, on confirm, downloads it and relaunches into
/// the new version. Reused by the startup check and the Help ▸ Check for Update
/// command. On a successful apply the process is replaced and this window never
/// returns; any failure is reported and the current version keeps running.
/// </summary>
public partial class UpdateWindow : Window
{
    private readonly IUpdateService _updateService;
    private bool _installing;

    public UpdateWindow(IUpdateService updateService, UpdateCheckResult check)
    {
        InitializeComponent();
        _updateService = updateService;

        VersionLine.Text =
            $"Version {check.NewVersion} is available. You are on v{check.CurrentVersion}.";

        if (string.IsNullOrWhiteSpace(check.ReleaseNotes))
            NotesBox.Visibility = Visibility.Collapsed;
        else
            NotesText.Text = check.ReleaseNotes;
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        _installing = true;

        InstallButton.IsEnabled = false;
        LaterButton.IsEnabled = false;
        ProgressArea.Visibility = Visibility.Visible;

        var progress = new Progress<int>(p =>
        {
            Bar.Value = p;
            ProgressLabel.Text = p >= 100 ? "Installing…" : $"Downloading update… {p}%";
        });

        try
        {
            await _updateService.DownloadAndApplyAsync(progress);
            // Success replaces the process — execution never reaches here.
        }
        catch (Exception ex)
        {
            _installing = false;
            DialogService.Error(
                $"The update could not be installed:\n{ex.Message}\n\n" +
                "The current version keeps working. Please try again later.",
                "Update Failed");
            DialogResult = false;
        }
    }

    private void Later_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    // Block closing the dialog while a download is in flight — a half-applied
    // update must not be left behind.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (_installing) e.Cancel = true;
        base.OnClosing(e);
    }
}
