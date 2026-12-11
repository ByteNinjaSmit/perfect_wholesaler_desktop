using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media.Imaging;

namespace POS.Client.Helpers;

/// <summary>
/// Holds the logo stamped on A4 prints. Prints can fire at once, so <see cref="Current"/> never waits:
/// it is the last downloaded business logo (cached on disk for offline use) or the bundled logo, and
/// <see cref="RefreshAsync"/> replaces it in the background. Images are frozen, so any thread may read them.
/// </summary>
public sealed class PrintLogoStore
{
    private const string BundledLogoUri = "/POS.Client;component/Resources/Images/perfectwholesalerlogo.png";
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(15);
    private static readonly HttpClient Http = new() { Timeout = DownloadTimeout };

    private readonly string _cachePath;
    private readonly Func<Uri, Task<byte[]>> _download;
    private volatile BitmapSource? _current;

    public PrintLogoStore(string cachePath, Func<Uri, Task<byte[]>>? download = null)
    {
        _cachePath = cachePath;
        _download = download ?? (uri => Http.GetByteArrayAsync(uri));
    }

    public BitmapSource Current => _current ??= ReadCache() ?? LoadBundled();

    /// <summary>
    /// Follows the business profile: no logo means the bundled one; a URL is downloaded and cached.
    /// A bad URL, a failed download or an unreadable image keeps the current logo.
    /// </summary>
    public async Task RefreshAsync(string? logoUrl)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(logoUrl))
            {
                File.Delete(_cachePath);
                _current = LoadBundled();
                return;
            }

            if (!Uri.TryCreate(logoUrl.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return;

            var bytes = await _download(uri).ConfigureAwait(false);
            _current = Decode(new MemoryStream(bytes));
            Directory.CreateDirectory(Path.GetDirectoryName(_cachePath)!);
            await File.WriteAllBytesAsync(_cachePath, bytes).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Print logo refresh failed: {ex.Message}");
        }
    }

    private BitmapSource? ReadCache()
    {
        try
        {
            return File.Exists(_cachePath) ? Decode(new MemoryStream(File.ReadAllBytes(_cachePath))) : null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Cached print logo unreadable: {ex.Message}");
            return null;
        }
    }

    private static BitmapSource LoadBundled()
    {
        using var stream = Application.GetResourceStream(new Uri(BundledLogoUri, UriKind.Relative))!.Stream;
        return Decode(stream);
    }

    private static BitmapSource Decode(Stream stream)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
