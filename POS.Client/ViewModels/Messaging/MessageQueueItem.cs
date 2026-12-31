using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Models;

namespace POS.Client.ViewModels.Messaging;

public enum QueueStatus { Waiting, Opened, Skipped }

/// <summary>One person in the message window's queue and what was done for them.</summary>
public sealed partial class MessageQueueItem : ObservableObject
{
    public MessageQueueItem(int number, MessageRecipient recipient)
    {
        Number = number;
        Recipient = recipient;
    }

    public int Number { get; }
    public MessageRecipient Recipient { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsOpened), nameof(IsSkipped))]
    private QueueStatus _status;

    /// <summary>Set once a payment reminder was asked for, so it is not sent twice from one window.</summary>
    public bool ReminderAsked { get; set; }

    public bool IsOpened => Status == QueueStatus.Opened;
    public bool IsSkipped => Status == QueueStatus.Skipped;

    // "Opened", never "sent": the user presses Send in WhatsApp.
    public string StatusText => Status switch
    {
        QueueStatus.Opened => "✔ Opened",
        QueueStatus.Skipped => "Skipped",
        _ => string.Empty,
    };
}
