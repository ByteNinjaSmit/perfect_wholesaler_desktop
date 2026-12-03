namespace POS.Client.Services.Interfaces;

/// <summary>Writes plain text to the system clipboard (kept behind an interface so view models stay testable).</summary>
public interface IClipboardService
{
    /// <summary>Copies <paramref name="text"/>; returns false when the clipboard is locked by another app.</summary>
    bool TrySetText(string text);
}
