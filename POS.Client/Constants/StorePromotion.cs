namespace POS.Client.Constants;

/// <summary>
/// "Shop online" promotion printed at the foot of every customer bill (Sale Invoice and
/// Sale Return, thermal and A4): a QR code to the e-commerce site plus a short line.
/// </summary>
public static class StorePromotion
{
    /// <summary>Address the QR code opens.</summary>
    public const string WebsiteUrl = "https://perfectwholesaler.in";

    /// <summary>Address as printed under the QR code.</summary>
    public const string WebsiteLabel = "perfectwholesaler.in";

    /// <summary>Headline ("Now shop online too!").</summary>
    public const string Headline = "आता ऑनलाइन खरेदी करा!";

    /// <summary>Why to visit ("Latest collection, home delivery").</summary>
    public const string Tagline = "नवीन कलेक्शन • घरपोच डिलिव्हरी";

    /// <summary>Call to action for the QR code.</summary>
    public const string ScanPrompt = "Scan & shop online 24x7";

    /// <summary>QR bitmap size in pixels; printed smaller, so it stays sharp.</summary>
    public const int QrPixels = 300;
}
