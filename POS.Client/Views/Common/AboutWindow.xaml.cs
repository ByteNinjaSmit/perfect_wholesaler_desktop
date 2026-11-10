using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using POS.Client.Services.Interfaces;

namespace POS.Client.Views.Common;

/// <summary>
/// Version / build / support panel opened from Help ▸ About. The "Check for
/// Update" button just records intent and closes; <c>MainViewModel</c> runs the
/// actual check so the result-handling flow lives in one place.
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>True when the user clicked "Check for Update" before closing.</summary>
    public bool CheckRequested { get; private set; }

    public AboutWindow(IUpdateService updateService)
    {
        InitializeComponent();

        VersionText.Text = $"Version {updateService.CurrentVersion}";
        EditionText.Text = updateService.CanApplyUpdates
            ? "Installed (auto-update enabled)"
            : "Portable / development (manual update)";

        var meta = ReadVersionMetadata();
        BuildDateText.Text = meta.BuildDate ?? "—";
        ServerText.Text = meta.ApiBaseUrl ?? updateService.FeedUrl;

        // Support contact comes from the business profile (Settings > Business), not a hard-coded address.
        var contact = string.Join("  |  ", new[] { Helpers.PrintBranding.BusinessEmail, Helpers.PrintBranding.BusinessPhone }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        SupportText.Text = contact.Length > 0 ? contact : "Contact your system administrator";
    }

    private void Check_Click(object sender, RoutedEventArgs e)
    {
        CheckRequested = true;
        DialogResult = true;
    }

    private static (string? BuildDate, string? ApiBaseUrl) ReadVersionMetadata()
    {
        // VERSION.json ships next to the executable (written by the release build).
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "VERSION.json");
            if (!File.Exists(path)) return (null, null);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;

            string? built = root.TryGetProperty("builtAtUtc", out var b) ? b.GetString() : null;
            string? api = root.TryGetProperty("apiBaseUrl", out var a) ? a.GetString() : null;

            if (DateTimeOffset.TryParse(built, out var dto))
                built = dto.ToLocalTime().ToString("dd MMM yyyy");

            return (built, api);
        }
        catch
        {
            return (null, null);
        }
    }
}
