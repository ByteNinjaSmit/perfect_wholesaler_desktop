namespace POS.Client.Services.Interfaces;

/// <summary>
/// Per-device memory of the firm / scope last used on a billing screen (see
/// <see cref="Constants.FirmSelectionScreens"/>), keyed by user scope. Best-effort:
/// never throws.
/// </summary>
public interface IFirmSelectionStore
{
    /// <summary>Remembered option key (<c>store:&lt;id&gt;</c> / <c>warehouse:&lt;id&gt;</c>) or null.</summary>
    string? GetLast(string screen);

    void Remember(string screen, string optionKey);
}
