using System.Windows;
using Microsoft.Win32;

namespace POS.Client.Services;

/// <summary>
/// Centralized, thread-safe user-facing dialogs. Every error/warning/info the
/// app wants the user to actually see goes through here, so messages surface as
/// a popup regardless of whether a given view binds an error banner.
///
/// All calls marshal to the WPF UI thread, so services and background tasks can
/// report problems without owning a Window reference.
/// </summary>
public static class DialogService
{
    private const string FallbackMessage = "An unexpected error occurred. Please try again.";

    /// <summary>
    /// When set, no real dialog is opened: messages go here, confirmations take the returned answer and
    /// file pickers act as cancelled. The test project sets it so test runs never pop up on the desktop.
    /// </summary>
    public static Func<string, string, bool>? Interceptor { get; set; }

    public static void Error(string message, string title = "Error") =>
        Show(message, title, MessageBoxImage.Error);

    public static void Warning(string message, string title = "Warning") =>
        Show(message, title, MessageBoxImage.Warning);

    public static void Info(string message, string title = "Information") =>
        Show(message, title, MessageBoxImage.Information);

    public static bool Confirm(string message, string title = "Confirm")
    {
        if (Interceptor != null) return Interceptor(message, title);

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return false;

        return dispatcher.Invoke(() =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes);
    }

    /// <summary>
    /// Prompt the user to pick an image file (JPEG / PNG / WebP). Returns the
    /// chosen path, or null if cancelled. Marshals to the UI thread.
    /// </summary>
    public static string? PickImage(string title = "Select an image")
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || Interceptor != null) return null;

        return dispatcher.Invoke(() =>
        {
            var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp",
                CheckFileExists = true,
                Multiselect = false,
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        });
    }

    /// <summary>Open-file prompt. <paramref name="filter"/> uses the standard "Name|*.ext" form. Returns null if cancelled.</summary>
    public static string? PickOpenFile(string title, string filter)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || Interceptor != null) return null;

        return dispatcher.Invoke(() =>
        {
            var dlg = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true, Multiselect = false };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        });
    }

    /// <summary>Save-file prompt with overwrite confirmation. Returns null if cancelled.</summary>
    public static string? PickSaveFile(string title, string filter, string defaultFileName)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || Interceptor != null) return null;

        return dispatcher.Invoke(() =>
        {
            var dlg = new SaveFileDialog
            {
                Title = title, Filter = filter, FileName = defaultFileName,
                AddExtension = true, OverwritePrompt = true,
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        });
    }

    private static void Show(string message, string title, MessageBoxImage icon)
    {
        if (string.IsNullOrWhiteSpace(message)) message = FallbackMessage;
        if (Interceptor != null) { Interceptor(message, title); return; }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        if (dispatcher.CheckAccess())
            MessageBox.Show(message, title, MessageBoxButton.OK, icon);
        else
            dispatcher.BeginInvoke(() => MessageBox.Show(message, title, MessageBoxButton.OK, icon));
    }
}
