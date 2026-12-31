using POS.Client.Models;
using POS.Client.Services;

namespace POS.Client.Helpers;

public enum ReminderOutcome { Sent, DryRun, Skipped, Failed }

/// <summary>What one payment reminder really did, in words. Shared by every screen that sends one.</summary>
public static class PaymentReminderText
{
    public const string Title = "Payment reminder";

    public static (ReminderOutcome Outcome, string Message) Describe(SendReminderResult result, string name, string mobile)
    {
        if (result.DryRun == true)
            return (ReminderOutcome.DryRun,
                $"Dry run: the reminder for {name} was not sent (WhatsApp sending is switched off).");
        if (result.Sent) return (ReminderOutcome.Sent, $"Payment reminder sent to {name} ({mobile}).");
        if (result.Skipped == true)
            return (ReminderOutcome.Skipped, $"Reminder for {name} was skipped{Reason(result.Status)}.");
        return (ReminderOutcome.Failed, $"Reminder for {name} could not be sent{Reason(result.Status)}.");
    }

    /// <summary>Tells the user in a dialog.</summary>
    public static void Report(SendReminderResult result, string name, string mobile)
    {
        var (outcome, message) = Describe(result, name, mobile);
        switch (outcome)
        {
            case ReminderOutcome.Skipped: DialogService.Warning(message, Title); break;
            case ReminderOutcome.Failed: DialogService.Error(message, Title); break;
            default: DialogService.Info(message, Title); break;
        }
    }

    public static string Reason(string status) => string.IsNullOrWhiteSpace(status) ? string.Empty : $" ({status})";
}
