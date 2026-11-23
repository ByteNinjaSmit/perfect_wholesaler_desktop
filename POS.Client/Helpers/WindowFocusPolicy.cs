namespace POS.Client.Helpers;

/// <summary>
/// Decides whether the main window may grab keyboard focus when it is (re)activated. A reactivation
/// (dialog closed, Alt+Tab) must never take focus from the field the cashier was typing in, or the
/// next digits would land in the barcode box instead.
/// </summary>
public static class WindowFocusPolicy
{
    /// <summary>
    /// True only when neither the keyboard nor the window's logical focus scope holds an element
    /// (WPF restores the previous element itself on reactivation), so shortcuts still have a target.
    /// </summary>
    public static bool ShouldClaimFocusOnActivate(object? keyboardFocused, object? logicalFocused) =>
        keyboardFocused is null && logicalFocused is null;
}
