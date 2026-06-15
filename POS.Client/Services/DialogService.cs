using System.Windows;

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

    public static void Error(string message, string title = "Error") =>
        Show(message, title, MessageBoxImage.Error);

    public static void Warning(string message, string title = "Warning") =>
        Show(message, title, MessageBoxImage.Warning);

    public static void Info(string message, string title = "Information") =>
        Show(message, title, MessageBoxImage.Information);

    public static bool Confirm(string message, string title = "Confirm")
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return false;

        return dispatcher.Invoke(() =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes);
    }

    private static void Show(string message, string title, MessageBoxImage icon)
    {
        if (string.IsNullOrWhiteSpace(message)) message = FallbackMessage;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;

        if (dispatcher.CheckAccess())
            MessageBox.Show(message, title, MessageBoxButton.OK, icon);
        else
            dispatcher.BeginInvoke(() => MessageBox.Show(message, title, MessageBoxButton.OK, icon));
    }
}
