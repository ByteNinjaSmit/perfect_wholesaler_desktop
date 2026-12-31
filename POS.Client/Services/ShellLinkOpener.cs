using System.Diagnostics;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public sealed class ShellLinkOpener : IExternalLinkOpener
{
    public void Open(string url)
    {
        // Web links only: the shell would otherwise run whatever a string names.
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only https links can be opened.");
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
