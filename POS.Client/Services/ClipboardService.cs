using System.Runtime.InteropServices;
using System.Windows;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>WPF clipboard writer. A clipboard held open by another process surfaces as false, not a crash.</summary>
public sealed class ClipboardService : IClipboardService
{
    public bool TrySetText(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException)
        {
            return false;
        }
    }
}
