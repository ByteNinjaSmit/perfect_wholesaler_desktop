using System;
using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Helpers;

/// <summary>
/// Builds a query string from a parameter map, dropping null/empty values and
/// URL-escaping the rest. Keeps service code free of repeated string juggling.
/// </summary>
public static class HttpQuery
{
    public static string Build(string path, Dictionary<string, object?> parameters)
    {
        var pairs = parameters
            .Where(kv => kv.Value != null && !string.IsNullOrWhiteSpace(kv.Value.ToString()))
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value!.ToString()!)}")
            .ToList();

        return pairs.Count == 0 ? path : $"{path}?{string.Join("&", pairs)}";
    }
}
