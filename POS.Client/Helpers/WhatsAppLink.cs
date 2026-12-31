namespace POS.Client.Helpers;

/// <summary>The wa.me link that opens a chat with the text already typed. Nothing is sent by opening it.</summary>
public static class WhatsAppLink
{
    private const string Base = "https://wa.me/91";

    /// <summary>The number as 10 digits, or null when it is not a valid Indian mobile.</summary>
    public static string? Mobile(string? value)
    {
        var mobile = IndianFormats.NormalizeMobile(value?.Trim());
        // ASCII digits only: the shared rule's \d also lets Devanagari digits through.
        return IndianFormats.IsValidRequiredMobile(mobile) && mobile.All(char.IsAsciiDigit) ? mobile : null;
    }

    public static string? Build(string? mobile, string text)
    {
        if (Mobile(mobile) is not { } digits) return null;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return $"{Base}{digits}?text={Uri.EscapeDataString(lines)}";
    }
}
