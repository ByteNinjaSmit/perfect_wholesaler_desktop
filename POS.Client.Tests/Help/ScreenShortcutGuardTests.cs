using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Help;

/// <summary>NF-D9: Esc must not reset a bill while the Help window is (or just was) active.</summary>
public class ScreenShortcutGuardTests
{
    [Fact] public void Allowed_WhenHostActiveAndNoHelp() => Assert.True(ScreenShortcutGuard.AllowReset(true, false, long.MaxValue));
    [Fact] public void Blocked_WhenHelpWindowActive() => Assert.False(ScreenShortcutGuard.AllowReset(true, true, long.MaxValue));
    [Fact] public void Blocked_WhenHostNotActive() => Assert.False(ScreenShortcutGuard.AllowReset(false, false, long.MaxValue));
    [Fact] public void Blocked_JustAfterHelpClosed() => Assert.False(ScreenShortcutGuard.AllowReset(true, false, ScreenShortcutGuard.HelpCloseGraceMs));
    [Fact] public void Allowed_AfterGracePeriod() => Assert.True(ScreenShortcutGuard.AllowReset(true, false, ScreenShortcutGuard.HelpCloseGraceMs + 1));
}
