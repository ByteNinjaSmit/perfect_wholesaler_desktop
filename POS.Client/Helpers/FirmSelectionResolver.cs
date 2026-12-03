namespace POS.Client.Helpers;

/// <summary>
/// Firm / scope pre-selection precedence: the remembered option, but only while it
/// is still in the allowed list (deactivated / removed firms are ignored silently);
/// otherwise the screen's existing default.
/// </summary>
public static class FirmSelectionResolver
{
    public static T? Resolve<T>(IReadOnlyList<T> allowed, Func<T, string> keyOf, string? remembered, T? fallback)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(keyOf);
        if (allowed == null || allowed.Count == 0) return fallback;
        if (string.IsNullOrWhiteSpace(remembered)) return fallback;

        return allowed.FirstOrDefault(o => string.Equals(keyOf(o), remembered, StringComparison.OrdinalIgnoreCase))
               ?? fallback;
    }
}
