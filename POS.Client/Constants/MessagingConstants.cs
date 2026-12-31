using POS.Client.Models;

namespace POS.Client.Constants;

/// <summary>
/// Messages the user sends from their own WhatsApp: endpoint, limits, texts and the standard templates shown when
/// the server cannot give its list (the same six the server ships with).
/// </summary>
public static class MessagingConstants
{
    public const string TemplatesEndpoint = "message-templates";

    public const int NameMaxLength = 60;
    public const int BodyMaxLength = 1000;

    /// <summary>A longer link may reach WhatsApp cut on some PCs: the window then suggests "Copy text".</summary>
    public const int LongLinkLength = 2000;

    public const string WindowTitle = "Send a message";
    public const string OpenText = "Open in WhatsApp";
    public const string OpenNextText = "Open next";
    public const string OpenAgainText = "Open again";

    public const string OldServerNote = "Saved templates need a newer server. The standard texts are shown.";
    public const string LoadFailedNote = "Could not load your saved templates, the standard texts are shown: ";
    public const string InvalidMobile = "This number is not a valid 10-digit mobile number.";
    public const string EmptyText = "Write a message first.";
    public const string Copied = "Message copied. Paste it in WhatsApp or anywhere else.";
    public const string CopyFailed = "Could not copy to the clipboard. Close any app that is locking it and retry.";
    public const string LongLinkNote = "This is a long message. If WhatsApp opens without all of it, use Copy text and paste.";

    /// <summary>The app only opens WhatsApp; the user presses Send there.</summary>
    public static string Opened(string name) => $"WhatsApp opened for {name} with the text ready. Press Send there.";

    public static string OpenFailed(string reason) => $"WhatsApp could not be opened: {reason}";

    public const string PaymentDueKey = "payment_due";

    public static IReadOnlyList<MessageTemplate> BuiltIns() => new[]
    {
        BuiltIn("thank_you", "Thank you",
            "Dear {name}, thank you for shopping with {business}. We are happy to have served you. - {store}"),
        BuiltIn("new_stock", "New stock",
            "Dear {name}, new stock has arrived at {store}. Please visit us and have a look. - {business}"),
        BuiltIn("offer", "Offer",
            "Dear {name}, we have a special offer for you at {store} for a limited time. Do visit us soon. - {business}"),
        BuiltIn(PaymentDueKey, "Payment due",
            "Dear {name}, a payment of {due} is pending with {business}. Kindly pay at your convenience. Thank you. - {store}"),
        BuiltIn("visit_again", "Visit us again",
            "Dear {name}, it has been a while since your last visit. We look forward to seeing you again at {store}. - {business}"),
        BuiltIn("festival_wishes", "Festival wishes",
            "Dear {name}, warm festival wishes to you and your family from all of us at {business}."),
    };

    private static MessageTemplate BuiltIn(string key, string name, string body) =>
        new() { Key = key, Name = name, Body = body };
}
