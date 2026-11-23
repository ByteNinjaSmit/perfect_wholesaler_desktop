using System.Windows;
using POS.Client.Views.Help;

namespace POS.Client.Helpers;

/// <summary>
/// Guards destructive screen shortcuts (Esc = Reset Bill) against the non-modal Help window (NF-D9).
/// Reset is only allowed when the screen's own window is the active window, no Help window is active,
/// and Help has not just been closed (the Esc that closes Help must never fall through to the screen).
/// </summary>
public static class ScreenShortcutGuard
{
    /// <summary>Grace period after Help closes during which Esc is still treated as "Help's Esc".</summary>
    public const int HelpCloseGraceMs = 400;

    private static long _helpClosedAtTicks = long.MinValue;

    /// <summary>Called by the Help window when it closes.</summary>
    public static void NotifyHelpClosed() => _helpClosedAtTicks = Environment.TickCount64;

    /// <summary>Pure rule: may Esc reset the current screen?</summary>
    public static bool AllowReset(bool hostWindowActive, bool helpWindowActive, long msSinceHelpClosed)
        => hostWindowActive && !helpWindowActive && msSinceHelpClosed > HelpCloseGraceMs;

    /// <summary>Evaluates <see cref="AllowReset(bool,bool,long)"/> for a screen hosted in a window.</summary>
    public static bool AllowReset(DependencyObject screen)
    {
        var host = Window.GetWindow(screen);
        var helpActive = false;
        if (Application.Current != null)
            foreach (Window w in Application.Current.Windows)
                if (w is HelpWindow && w.IsActive) { helpActive = true; break; }
        var since = _helpClosedAtTicks == long.MinValue ? long.MaxValue : Environment.TickCount64 - _helpClosedAtTicks;
        return AllowReset(host?.IsActive == true, helpActive, since);
    }
}
