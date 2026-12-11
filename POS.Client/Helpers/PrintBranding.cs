using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Process-wide cache of the print letterhead, company logo and the
/// "Authorised Signatory" image so every print window can stamp it without each view-model having to fetch the business /
/// store profile. Refreshed after login and whenever the signature is changed
/// in Settings.
///
/// Resolution: a store's own uploaded signature wins; otherwise the
/// business-level signature is used.
/// </summary>
public static class PrintBranding
{
    private static string _businessSignatureUrl = string.Empty;
    private static readonly PrintLogoStore _logo =
        new(Path.Combine(LocalStorePaths.AppDataFolder, LocalStorePaths.PrintLogoFile));

    /// <summary>Company logo for A4 prints: the uploaded business logo, else the bundled one.</summary>
    public static BitmapSource Logo => _logo.Current;

    /// <summary>Business letterhead used as the default firm details on prints (blank until loaded).</summary>
    public static string BusinessName    { get; private set; } = string.Empty;
    public static string BusinessAddress { get; private set; } = string.Empty;
    public static string BusinessPhone   { get; private set; } = string.Empty;
    public static string BusinessEmail   { get; private set; } = string.Empty;
    public static string BusinessGstin   { get; private set; } = string.Empty;
    // storeId -> signature url, and store name -> signature url (prints often
    // only know the store by name because FirmName = the store's name).
    private static readonly Dictionary<string, string> _byStoreId = new();
    private static readonly Dictionary<string, string> _byStoreName =
        new(System.StringComparer.OrdinalIgnoreCase);

    /// <summary>Replace the cache from a freshly loaded business + store list.</summary>
    public static void Load(Business? business, IEnumerable<Store>? stores)
    {
        _businessSignatureUrl = business?.Signature?.Trim() ?? string.Empty;
        BusinessName    = business?.Name?.Trim() ?? string.Empty;
        BusinessAddress = business?.Address?.FullAddress?.Trim() ?? string.Empty;
        BusinessPhone   = business?.Phone?.Trim() ?? string.Empty;
        BusinessEmail   = business?.Email?.Trim() ?? string.Empty;
        BusinessGstin   = business?.Gstin?.Trim() ?? string.Empty;
        // A missing business means the fetch failed: keep the logo already cached.
        if (business != null) _ = _logo.RefreshAsync(business.Logo);
        _byStoreId.Clear();
        _byStoreName.Clear();
        foreach (var s in stores ?? Enumerable.Empty<Store>())
        {
            if (string.IsNullOrWhiteSpace(s.Signature)) continue;
            if (!string.IsNullOrWhiteSpace(s.Id)) _byStoreId[s.Id] = s.Signature.Trim();
            if (!string.IsNullOrWhiteSpace(s.Name)) _byStoreName[s.Name.Trim()] = s.Signature.Trim();
        }
    }

    /// <summary>Update just the business-level signature (after a Settings save).</summary>
    public static void SetBusinessSignature(string? url)
        => _businessSignatureUrl = url?.Trim() ?? string.Empty;

    /// <summary>Update one store's signature (after a Store Settings save).</summary>
    public static void SetStoreSignature(string? storeId, string? storeName, string? url)
    {
        var clean = url?.Trim() ?? string.Empty;
        void Apply(Dictionary<string, string> map, string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            if (string.IsNullOrEmpty(clean)) map.Remove(key.Trim());
            else map[key.Trim()] = clean;
        }
        Apply(_byStoreId, storeId);
        Apply(_byStoreName, storeName);
    }

    /// <summary>Signature URL for a store (by id or name), falling back to the business one.</summary>
    public static string ResolveSignature(string? storeIdOrName)
    {
        if (!string.IsNullOrWhiteSpace(storeIdOrName))
        {
            if (_byStoreId.TryGetValue(storeIdOrName, out var byId) && !string.IsNullOrWhiteSpace(byId))
                return byId;
            if (_byStoreName.TryGetValue(storeIdOrName.Trim(), out var byName) && !string.IsNullOrWhiteSpace(byName))
                return byName;
        }
        return _businessSignatureUrl;
    }
}
