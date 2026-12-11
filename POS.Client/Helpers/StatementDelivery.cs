using System.Diagnostics;
using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services;

namespace POS.Client.Helpers;

/// <summary>What happens after a statement leaves the server: open a saved PDF, report a WhatsApp send.</summary>
public static class StatementDelivery
{
    public static void OpenSavedFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { DialogService.Info($"The statement was saved:\n\n{path}", "Saved"); }
    }

    // "skipped" arrives as a reason string (e.g. "no-mobile") or a boolean; false means not skipped.
    private static bool IsSkipped(PartyStatementWhatsAppResult r) =>
        r.Status == PartyStatementConstants.WhatsAppSkipped
        || (!string.IsNullOrWhiteSpace(r.Skipped) && !string.Equals(r.Skipped, "false", StringComparison.OrdinalIgnoreCase));

    public static void ReportWhatsApp(PartyStatementWhatsAppResult result, string partyName)
    {
        if (result.Sent || result.Status == PartyStatementConstants.WhatsAppSent)
        {
            DialogService.Info($"Statement sent to {partyName} on WhatsApp.", "WhatsApp");
        }
        else if (result.DryRun == true || result.Status == PartyStatementConstants.WhatsAppDryRun)
        {
            DialogService.Info("WhatsApp is not enabled on the server (dry run). Nothing was sent.", "WhatsApp");
        }
        else if (IsSkipped(result))
        {
            DialogService.Warning($"Not sent: {partyName} has no mobile number on file.", "WhatsApp");
        }
        else
        {
            var detail = string.IsNullOrWhiteSpace(result.Error) ? string.Empty : $"\n\n{result.Error}";
            DialogService.Error($"The statement could not be sent to {partyName}.{detail}", "WhatsApp");
        }
    }
}
