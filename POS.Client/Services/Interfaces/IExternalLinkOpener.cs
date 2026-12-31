namespace POS.Client.Services.Interfaces;

/// <summary>Hands a web link to Windows (kept behind an interface so tests never open a browser).</summary>
public interface IExternalLinkOpener
{
    /// <summary>Throws when Windows cannot open the link.</summary>
    void Open(string url);
}
